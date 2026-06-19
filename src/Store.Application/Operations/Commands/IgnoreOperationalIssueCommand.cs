using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Operations;

namespace Store.Application.Operations.Commands;

public sealed record IgnoreOperationalIssueCommand(Guid IssueId, string Reason) : ICommand;

internal sealed class IgnoreOperationalIssueCommandValidator : AbstractValidator<IgnoreOperationalIssueCommand>
{
    public IgnoreOperationalIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class IgnoreOperationalIssueCommandHandler : ICommandHandler<IgnoreOperationalIssueCommand>
{
    private readonly IOperationalIssueRepository _issues;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<IgnoreOperationalIssueCommand> _validator;

    public IgnoreOperationalIssueCommandHandler(
        IOperationalIssueRepository issues,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<IgnoreOperationalIssueCommand> validator)
    {
        _issues = issues;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(IgnoreOperationalIssueCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var issue = await _issues.GetByIdAsync(command.IssueId, cancellationToken)
            ?? throw new NotFoundException(nameof(OrderOperationalIssue), command.IssueId);

        // Ignorar exige um admin identificado (não há fluxo de sistema para isso).
        var adminId = _currentUser.UserId
            ?? throw new BusinessRuleException("Ação disponível apenas para administradores autenticados.");

        issue.Ignore(command.Reason, _clock.UtcNow, adminId);
        _issues.Update(issue);

        await _audit.LogAsync(
            AdminAuditAction.OperationalIssueIgnored,
            AuditedEntityType.OperationalIssue,
            issue.Id.ToString(),
            issue.IssueType.ToString(),
            $"Issue operacional {issue.IssueType} do pedido ignorada.",
            metadata: new { issue.OrderId, command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
