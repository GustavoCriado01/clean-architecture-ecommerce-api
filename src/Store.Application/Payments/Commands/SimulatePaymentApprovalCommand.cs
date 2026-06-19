using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Payments.Services;
using Store.Domain.Auditing;
using Store.Domain.Payments;

namespace Store.Application.Payments.Commands;

public sealed record SimulatePaymentApprovalCommand(Guid PaymentId) : ICommand;

internal sealed class SimulatePaymentApprovalCommandValidator : AbstractValidator<SimulatePaymentApprovalCommand>
{
    public SimulatePaymentApprovalCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}

// ADR-034 — a aprovação manual passa pela MESMA regra do checkout/webhook
// (IPaymentApprovalService): consome reserva + paga + cria frete no caminho feliz;
// no caminho de inconsistência (pedido já cancelado/expirado) NÃO reabre o pedido,
// registra issue e tenta estorno automático.
internal sealed class SimulatePaymentApprovalCommandHandler : ICommandHandler<SimulatePaymentApprovalCommand>
{
    private readonly IPaymentApprovalService _approval;
    private readonly IPaymentRepository _payments;
    private readonly IOrderRepository _orders;
    private readonly IAdminAuditLogger _audit;
    private readonly IValidator<SimulatePaymentApprovalCommand> _validator;

    public SimulatePaymentApprovalCommandHandler(
        IPaymentApprovalService approval,
        IPaymentRepository payments,
        IOrderRepository orders,
        IAdminAuditLogger audit,
        IValidator<SimulatePaymentApprovalCommand> validator)
    {
        _approval = approval;
        _payments = payments;
        _orders = orders;
        _audit = audit;
        _validator = validator;
    }

    public async Task HandleAsync(SimulatePaymentApprovalCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var payment = await _payments.GetByIdAsync(command.PaymentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Payment), command.PaymentId);
        var order = await _orders.GetByIdAsync(payment.OrderId, cancellationToken);

        // Trilha administrativa (a issue eventual NÃO substitui a auditoria da ação).
        // Encena o log; o IPaymentApprovalService comita a transação (mesmo DbContext).
        await _audit.LogAsync(
            AdminAuditAction.PaymentStatusChanged,
            AuditedEntityType.Payment,
            payment.Id.ToString(),
            order?.OrderNumber,
            $"Aprovação de pagamento do pedido #{order?.OrderNumber} processada manualmente.",
            after: new { Action = "ApprovalRequested" },
            cancellationToken: cancellationToken);

        await _approval.ApproveAsync(new PaymentApprovalRequest(command.PaymentId), cancellationToken);
    }
}
