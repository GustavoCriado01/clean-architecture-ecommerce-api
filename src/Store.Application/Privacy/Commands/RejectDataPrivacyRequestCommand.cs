using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Privacy;

namespace Store.Application.Privacy.Commands;

/// <summary>Admin rejeita uma solicitação LGPD (motivo obrigatório). Libera a marca de exclusão no cliente.</summary>
public sealed record RejectDataPrivacyRequestCommand(Guid RequestId, string Reason) : ICommand;

internal sealed class RejectDataPrivacyRequestCommandValidator : AbstractValidator<RejectDataPrivacyRequestCommand>
{
    public RejectDataPrivacyRequestCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Informe o motivo da rejeição.").MaximumLength(1000);
    }
}

internal sealed class RejectDataPrivacyRequestCommandHandler : ICommandHandler<RejectDataPrivacyRequestCommand>
{
    private readonly IDataPrivacyRequestRepository _requests;
    private readonly ICustomerRepository _customers;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RejectDataPrivacyRequestCommand> _validator;

    public RejectDataPrivacyRequestCommandHandler(
        IDataPrivacyRequestRepository requests,
        ICustomerRepository customers,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RejectDataPrivacyRequestCommand> validator)
    {
        _requests = requests;
        _customers = customers;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RejectDataPrivacyRequestCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var request = await _requests.GetByIdAsync(command.RequestId, cancellationToken)
            ?? throw new NotFoundException(nameof(DataPrivacyRequest), command.RequestId);

        var now = _clock.UtcNow;
        request.Reject(adminId, command.Reason, now);
        _requests.Update(request);

        var customer = await _customers.GetByIdAsync(request.CustomerId, cancellationToken);
        if (customer is not null)
        {
            customer.ClearDeletionRequest();
            _customers.Update(customer);
        }

        await _audit.LogAsync(
            AdminAuditAction.DataPrivacyRequestRejected,
            AuditedEntityType.DataPrivacyRequest,
            request.Id.ToString(),
            request.Type.ToString(),
            $"Solicitação LGPD ({request.Type}) rejeitada.",
            metadata: new { request.CustomerId, command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
