using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Payments.Services;
using Store.Application.Shipping;
using Store.Domain.Auditing;
using Store.Domain.Operations;
using Store.Domain.Payments;
using Store.Domain.Shipping;

namespace Store.Application.Operations.Commands;

/// <summary>
/// Reexecuta a ação segura associada à issue (ADR-034): reprocessar criação de
/// frete, re-tentar estorno ou re-tentar cancelamento de frete. Tipos sem ação
/// automática segura (ex.: OrderStuck) não são retryáveis por aqui.
/// </summary>
public sealed record RetryOperationalIssueCommand(Guid IssueId) : ICommand;

internal sealed class RetryOperationalIssueCommandValidator : AbstractValidator<RetryOperationalIssueCommand>
{
    public RetryOperationalIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
    }
}

internal sealed class RetryOperationalIssueCommandHandler : ICommandHandler<RetryOperationalIssueCommand>
{
    private readonly IOperationalIssueRepository _issues;
    private readonly IShipmentRepository _shipments;
    private readonly IShipmentService _shipmentService;
    private readonly IPaymentRepository _payments;
    private readonly IPaymentRefundService _refundService;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RetryOperationalIssueCommand> _validator;

    public RetryOperationalIssueCommandHandler(
        IOperationalIssueRepository issues,
        IShipmentRepository shipments,
        IShipmentService shipmentService,
        IPaymentRepository payments,
        IPaymentRefundService refundService,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RetryOperationalIssueCommand> validator)
    {
        _issues = issues;
        _shipments = shipments;
        _shipmentService = shipmentService;
        _payments = payments;
        _refundService = refundService;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RetryOperationalIssueCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var issue = await _issues.GetByIdAsync(command.IssueId, cancellationToken)
            ?? throw new NotFoundException(nameof(OrderOperationalIssue), command.IssueId);

        if (issue.IsTerminal())
            throw new BusinessRuleException("Issue já está resolvida/ignorada — nada a reprocessar.");

        // Auditoria encenada antes (entra no mesmo SaveChanges do efeito).
        await _audit.LogAsync(
            AdminAuditAction.OperationalIssueRetried,
            AuditedEntityType.OperationalIssue,
            issue.Id.ToString(),
            issue.IssueType.ToString(),
            $"Reprocessamento manual da issue {issue.IssueType} do pedido.",
            metadata: new { issue.OrderId },
            cancellationToken: cancellationToken);

        switch (issue.IssueType)
        {
            case OperationalIssueType.ShipmentCreationFailedAfterPayment:
                await RetryShipmentCreationAsync(issue, cancellationToken);
                break;

            case OperationalIssueType.ShipmentCancelFailed:
                await RetryShipmentCancelAsync(issue, cancellationToken);
                break;

            case OperationalIssueType.RefundFailed:
            case OperationalIssueType.PaymentApprovedAfterCancellation:
            case OperationalIssueType.PaymentApprovedAfterReservationExpired:
            case OperationalIssueType.PaymentApprovedAfterOrderExpired:
            case OperationalIssueType.StockUnavailableAfterLatePayment:
                await RetryRefundAsync(issue, cancellationToken);
                break;

            default:
                throw new BusinessRuleException(
                    $"A issue do tipo {issue.IssueType} não suporta reprocessamento automático. Resolva manualmente.");
        }
    }

    private async Task RetryShipmentCreationAsync(OrderOperationalIssue issue, CancellationToken ct)
    {
        var shipment = await _shipments.GetByOrderIdAsync(issue.OrderId, ct)
            ?? throw new BusinessRuleException("Não há frete associado ao pedido para reprocessar.");

        // RetryCreationAsync salva e resolve a issue aberta em caso de sucesso.
        await _shipmentService.RetryCreationAsync(shipment.Id, ct);
        await _unitOfWork.SaveChangesAsync(ct); // garante o flush da auditoria encenada
    }

    private async Task RetryShipmentCancelAsync(OrderOperationalIssue issue, CancellationToken ct)
    {
        await _shipmentService.RequestCancelForOrderAsync(issue.OrderId, ct);

        var shipment = await _shipments.GetByOrderIdAsync(issue.OrderId, ct);
        if (shipment is not null && shipment.Status == ShipmentStatus.Cancelled)
            issue.Resolve("Frete cancelado com sucesso na nova tentativa.", _clock.UtcNow, _currentUser.UserId);
        else
            issue.RegisterRetry(_clock.UtcNow, shipment?.LastError);

        _issues.Update(issue);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    private async Task RetryRefundAsync(OrderOperationalIssue issue, CancellationToken ct)
    {
        var payment = await _payments.GetByOrderIdAsync(issue.OrderId, ct)
            ?? throw new BusinessRuleException("Não há pagamento associado ao pedido para estornar.");

        if (payment.Status is not (PaymentStatus.RefundFailed or PaymentStatus.RefundPending
            or PaymentStatus.Approved or PaymentStatus.LateApproved))
        {
            throw new BusinessRuleException(
                $"Pagamento em status '{payment.Status}' não pode ser estornado novamente.");
        }

        var ok = await _refundService.TryRefundAsync(payment, issue.OrderId, ct);
        if (ok)
            issue.Resolve("Estorno efetuado com sucesso na nova tentativa.", _clock.UtcNow, _currentUser.UserId);
        else
            issue.RegisterRetry(_clock.UtcNow, payment.RefundFailureReason);

        _issues.Update(issue);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
