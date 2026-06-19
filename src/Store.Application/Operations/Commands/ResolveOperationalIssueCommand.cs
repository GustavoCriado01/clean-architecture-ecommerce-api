using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Operations;

namespace Store.Application.Operations.Commands;

public sealed record ResolveOperationalIssueCommand(Guid IssueId, string Resolution) : ICommand;

internal sealed class ResolveOperationalIssueCommandValidator : AbstractValidator<ResolveOperationalIssueCommand>
{
    public ResolveOperationalIssueCommandValidator()
    {
        RuleFor(x => x.IssueId).NotEmpty();
        RuleFor(x => x.Resolution).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class ResolveOperationalIssueCommandHandler : ICommandHandler<ResolveOperationalIssueCommand>
{
    private readonly IOperationalIssueRepository _issues;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ResolveOperationalIssueCommand> _validator;

    public ResolveOperationalIssueCommandHandler(
        IOperationalIssueRepository issues,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<ResolveOperationalIssueCommand> validator)
    {
        _issues = issues;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ResolveOperationalIssueCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var issue = await _issues.GetByIdAsync(command.IssueId, cancellationToken)
            ?? throw new NotFoundException(nameof(OrderOperationalIssue), command.IssueId);

        issue.Resolve(command.Resolution, _clock.UtcNow, _currentUser.UserId);
        _issues.Update(issue);

        await _audit.LogAsync(
            AdminAuditAction.OperationalIssueResolved,
            AuditedEntityType.OperationalIssue,
            issue.Id.ToString(),
            issue.IssueType.ToString(),
            $"Issue operacional {issue.IssueType} do pedido resolvida manualmente.",
            metadata: new { issue.OrderId, command.Resolution },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
