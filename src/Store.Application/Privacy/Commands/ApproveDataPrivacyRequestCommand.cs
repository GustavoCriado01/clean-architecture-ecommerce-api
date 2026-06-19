using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Privacy;
using Store.Domain.Auditing;
using Store.Domain.Privacy;

namespace Store.Application.Privacy.Commands;

/// <summary>
/// Admin aprova uma solicitação LGPD: aprova → anonimiza o cliente (idempotente,
/// transacional) → conclui a solicitação → auditoria. Tudo num único SaveChanges.
/// </summary>
public sealed record ApproveDataPrivacyRequestCommand(Guid RequestId, string? Notes = null) : ICommand;

internal sealed class ApproveDataPrivacyRequestCommandHandler : ICommandHandler<ApproveDataPrivacyRequestCommand>
{
    private readonly IDataPrivacyRequestRepository _requests;
    private readonly ICustomerAnonymizationService _anonymization;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;

    public ApproveDataPrivacyRequestCommandHandler(
        IDataPrivacyRequestRepository requests,
        ICustomerAnonymizationService anonymization,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork)
    {
        _requests = requests;
        _anonymization = anonymization;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(ApproveDataPrivacyRequestCommand command, CancellationToken cancellationToken)
    {
        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var request = await _requests.GetByIdAsync(command.RequestId, cancellationToken)
            ?? throw new NotFoundException(nameof(DataPrivacyRequest), command.RequestId);

        var now = _clock.UtcNow;
        request.Approve(adminId, now, command.Notes);

        // Anonimização básica (não comita — este handler é dono da transação).
        await _anonymization.AnonymizeAsync(request.CustomerId, "Solicitação LGPD aprovada", cancellationToken);

        request.Complete(now);
        _requests.Update(request);

        await _audit.LogAsync(
            AdminAuditAction.DataPrivacyRequestApproved,
            AuditedEntityType.DataPrivacyRequest,
            request.Id.ToString(),
            request.Type.ToString(),
            $"Solicitação LGPD ({request.Type}) aprovada e cliente anonimizado.",
            metadata: new { request.CustomerId },
            cancellationToken: cancellationToken);

        await _audit.LogAsync(
            AdminAuditAction.CustomerAnonymized,
            AuditedEntityType.Customer,
            request.CustomerId.ToString(),
            "Cliente Anonimizado",
            "Dados pessoais do cliente anonimizados (LGPD).",
            metadata: new { request.CustomerId, RequestId = request.Id },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
