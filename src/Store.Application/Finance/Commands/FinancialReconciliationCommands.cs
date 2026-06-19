using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Finance;

namespace Store.Application.Finance.Commands;

// ADR-042 — execução manual + tratamento de divergências. Cada ação audita (AdminAuditLog).

public sealed record RunFinancialReconciliationCommand(
    string? Provider,
    DateTime PeriodStart,
    DateTime PeriodEnd) : ICommand<Guid>;

public sealed record ReviewFinancialReconciliationItemCommand(Guid ItemId, string? Note = null) : ICommand;
public sealed record IgnoreFinancialReconciliationItemCommand(Guid ItemId, string? Note = null) : ICommand;
public sealed record ResolveFinancialReconciliationItemCommand(Guid ItemId, string? Note = null) : ICommand;

internal sealed class RunFinancialReconciliationCommandValidator : AbstractValidator<RunFinancialReconciliationCommand>
{
    public RunFinancialReconciliationCommandValidator()
    {
        RuleFor(x => x.Provider).MaximumLength(50);
        RuleFor(x => x.PeriodEnd).GreaterThan(x => x.PeriodStart)
            .WithMessage("O fim do período deve ser posterior ao início.");
    }
}

internal sealed class ReviewFinancialReconciliationItemCommandValidator
    : AbstractValidator<ReviewFinancialReconciliationItemCommand>
{
    public ReviewFinancialReconciliationItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class IgnoreFinancialReconciliationItemCommandValidator
    : AbstractValidator<IgnoreFinancialReconciliationItemCommand>
{
    public IgnoreFinancialReconciliationItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class ResolveFinancialReconciliationItemCommandValidator
    : AbstractValidator<ResolveFinancialReconciliationItemCommand>
{
    public ResolveFinancialReconciliationItemCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class RunFinancialReconciliationCommandHandler : ICommandHandler<RunFinancialReconciliationCommand, Guid>
{
    private readonly IFinancialReconciliationService _service;
    private readonly IFinancialReconciliationRepository _repo;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RunFinancialReconciliationCommand> _validator;

    public RunFinancialReconciliationCommandHandler(
        IFinancialReconciliationService service, IFinancialReconciliationRepository repo, IAdminAuditLogger audit,
        ICurrentUserService currentUser, IUnitOfWork unitOfWork, IValidator<RunFinancialReconciliationCommand> validator)
    {
        _service = service;
        _repo = repo;
        _audit = audit;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(RunFinancialReconciliationCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var runId = await _service.RunAsync(
            command.Provider, command.PeriodStart, command.PeriodEnd,
            FinancialReconciliationTrigger.Manual, adminId, cancellationToken);

        var run = await _repo.GetRunByIdAsync(runId, cancellationToken);
        await _audit.LogAsync(
            AdminAuditAction.FinancialReconciliationExecuted, AuditedEntityType.FinancialReconciliationRun,
            runId.ToString(), run?.Provider ?? command.Provider,
            $"Reconciliação financeira executada para o período {command.PeriodStart:yyyy-MM-dd} a {command.PeriodEnd:yyyy-MM-dd}.",
            metadata: new { provider = run?.Provider, divergences = run?.TotalDivergent, status = run?.Status.ToString() },
            cancellationToken: cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return runId;
    }
}

internal abstract class FinancialReconciliationItemCommandHandlerBase
{
    protected readonly IFinancialReconciliationRepository Repo;
    protected readonly IAdminAuditLogger Audit;
    protected readonly ICurrentUserService CurrentUser;
    protected readonly IDateTimeProvider Clock;
    protected readonly IUnitOfWork UnitOfWork;

    protected FinancialReconciliationItemCommandHandlerBase(
        IFinancialReconciliationRepository repo, IAdminAuditLogger audit,
        ICurrentUserService currentUser, IDateTimeProvider clock, IUnitOfWork unitOfWork)
    {
        Repo = repo;
        Audit = audit;
        CurrentUser = currentUser;
        Clock = clock;
        UnitOfWork = unitOfWork;
    }

    protected async Task<(FinancialReconciliationItem Item, Guid AdminId)> LoadAsync(Guid itemId, CancellationToken ct)
    {
        var adminId = CurrentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");
        var item = await Repo.GetItemByIdAsync(itemId, ct)
            ?? throw new NotFoundException(nameof(FinancialReconciliationItem), itemId);
        return (item, adminId);
    }

    protected async Task AuditAsync(
        AdminAuditAction action, FinancialReconciliationItem item, string description, string? note, CancellationToken ct)
    {
        await Audit.LogAsync(
            action, AuditedEntityType.FinancialReconciliationItem, item.Id.ToString(),
            item.DivergenceType.ToString(), description,
            metadata: note is null ? null : new { note }, cancellationToken: ct);
    }
}

internal sealed class ReviewFinancialReconciliationItemCommandHandler
    : FinancialReconciliationItemCommandHandlerBase, ICommandHandler<ReviewFinancialReconciliationItemCommand>
{
    private readonly IValidator<ReviewFinancialReconciliationItemCommand> _validator;

    public ReviewFinancialReconciliationItemCommandHandler(
        IFinancialReconciliationRepository repo, IAdminAuditLogger audit, ICurrentUserService currentUser,
        IDateTimeProvider clock, IUnitOfWork unitOfWork, IValidator<ReviewFinancialReconciliationItemCommand> validator)
        : base(repo, audit, currentUser, clock, unitOfWork) => _validator = validator;

    public async Task HandleAsync(ReviewFinancialReconciliationItemCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var (item, adminId) = await LoadAsync(command.ItemId, cancellationToken);
        item.MarkReviewed(adminId, command.Note, Clock.UtcNow);
        Repo.UpdateItem(item);
        await AuditAsync(AdminAuditAction.FinancialReconciliationItemReviewed, item,
            $"Divergência '{item.DivergenceType}' marcada como revisada.", command.Note, cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class IgnoreFinancialReconciliationItemCommandHandler
    : FinancialReconciliationItemCommandHandlerBase, ICommandHandler<IgnoreFinancialReconciliationItemCommand>
{
    private readonly IValidator<IgnoreFinancialReconciliationItemCommand> _validator;

    public IgnoreFinancialReconciliationItemCommandHandler(
        IFinancialReconciliationRepository repo, IAdminAuditLogger audit, ICurrentUserService currentUser,
        IDateTimeProvider clock, IUnitOfWork unitOfWork, IValidator<IgnoreFinancialReconciliationItemCommand> validator)
        : base(repo, audit, currentUser, clock, unitOfWork) => _validator = validator;

    public async Task HandleAsync(IgnoreFinancialReconciliationItemCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var (item, adminId) = await LoadAsync(command.ItemId, cancellationToken);
        item.Ignore(adminId, command.Note, Clock.UtcNow);
        Repo.UpdateItem(item);
        await AuditAsync(AdminAuditAction.FinancialReconciliationItemIgnored, item,
            $"Divergência '{item.DivergenceType}' ignorada.", command.Note, cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class ResolveFinancialReconciliationItemCommandHandler
    : FinancialReconciliationItemCommandHandlerBase, ICommandHandler<ResolveFinancialReconciliationItemCommand>
{
    private readonly IValidator<ResolveFinancialReconciliationItemCommand> _validator;

    public ResolveFinancialReconciliationItemCommandHandler(
        IFinancialReconciliationRepository repo, IAdminAuditLogger audit, ICurrentUserService currentUser,
        IDateTimeProvider clock, IUnitOfWork unitOfWork, IValidator<ResolveFinancialReconciliationItemCommand> validator)
        : base(repo, audit, currentUser, clock, unitOfWork) => _validator = validator;

    public async Task HandleAsync(ResolveFinancialReconciliationItemCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var (item, adminId) = await LoadAsync(command.ItemId, cancellationToken);
        item.Resolve(adminId, command.Note, Clock.UtcNow);
        Repo.UpdateItem(item);
        await AuditAsync(AdminAuditAction.FinancialReconciliationItemResolved, item,
            $"Divergência '{item.DivergenceType}' resolvida.", command.Note, cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}
