using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Operations;

namespace Store.Application.Operations.Commands;

// ADR-041 — ações manuais do admin sobre alertas (somente Administrator pela RBAC
// na API). Cada ação registra AdminAuditLog.

public sealed record AcknowledgeOperationalAlertCommand(Guid AlertId) : ICommand;
public sealed record ResolveOperationalAlertCommand(Guid AlertId, string? Note = null) : ICommand;
public sealed record IgnoreOperationalAlertCommand(Guid AlertId, string? Note = null) : ICommand;

internal sealed class OperationalAlertCommandValidators
    : AbstractValidator<ResolveOperationalAlertCommand>
{
    public OperationalAlertCommandValidators()
    {
        RuleFor(x => x.AlertId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class IgnoreOperationalAlertCommandValidator : AbstractValidator<IgnoreOperationalAlertCommand>
{
    public IgnoreOperationalAlertCommandValidator()
    {
        RuleFor(x => x.AlertId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

internal sealed class AcknowledgeOperationalAlertCommandValidator : AbstractValidator<AcknowledgeOperationalAlertCommand>
{
    public AcknowledgeOperationalAlertCommandValidator() => RuleFor(x => x.AlertId).NotEmpty();
}

internal abstract class OperationalAlertCommandHandlerBase
{
    protected readonly IOperationalAlertRepository Alerts;
    protected readonly IAdminAuditLogger Audit;
    protected readonly ICurrentUserService CurrentUser;
    protected readonly IDateTimeProvider Clock;
    protected readonly IUnitOfWork UnitOfWork;

    protected OperationalAlertCommandHandlerBase(
        IOperationalAlertRepository alerts, IAdminAuditLogger audit,
        ICurrentUserService currentUser, IDateTimeProvider clock, IUnitOfWork unitOfWork)
    {
        Alerts = alerts;
        Audit = audit;
        CurrentUser = currentUser;
        Clock = clock;
        UnitOfWork = unitOfWork;
    }

    protected async Task<(OperationalAlert Alert, Guid AdminId)> LoadAsync(Guid alertId, CancellationToken ct)
    {
        var adminId = CurrentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");
        var alert = await Alerts.GetByIdAsync(alertId, ct)
            ?? throw new NotFoundException(nameof(OperationalAlert), alertId);
        return (alert, adminId);
    }

    /// <summary>
    /// Resolver/ignorar um alerta CRÍTICO exige uma nota (ADR-044). Garante registro
    /// do porquê e lembra o operador de que a ação só marca o alerta — não corrige
    /// automaticamente o pedido/pagamento subjacente.
    /// </summary>
    protected static void EnsureNoteForCriticalAlert(OperationalAlert alert, string? note)
    {
        if (alert.Severity == OperationalAlertSeverity.Critical && string.IsNullOrWhiteSpace(note))
        {
            throw new BusinessRuleException(
                "Informe uma nota para resolver/ignorar um alerta crítico. " +
                "Esta ação apenas marca o alerta — não corrige automaticamente o pedido ou pagamento.",
                BusinessRuleCodes.NoteRequired);
        }
    }
}

internal sealed class AcknowledgeOperationalAlertCommandHandler
    : OperationalAlertCommandHandlerBase, ICommandHandler<AcknowledgeOperationalAlertCommand>
{
    public AcknowledgeOperationalAlertCommandHandler(
        IOperationalAlertRepository alerts, IAdminAuditLogger audit,
        ICurrentUserService currentUser, IDateTimeProvider clock, IUnitOfWork unitOfWork)
        : base(alerts, audit, currentUser, clock, unitOfWork) { }

    public async Task HandleAsync(AcknowledgeOperationalAlertCommand command, CancellationToken cancellationToken)
    {
        var (alert, adminId) = await LoadAsync(command.AlertId, cancellationToken);
        alert.Acknowledge(adminId, Clock.UtcNow);
        Alerts.Update(alert);
        await Audit.LogAsync(
            AdminAuditAction.OperationalAlertAcknowledged, AuditedEntityType.OperationalAlert,
            alert.Id.ToString(), alert.Title, $"Alerta '{alert.Title}' reconhecido.",
            cancellationToken: cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class ResolveOperationalAlertCommandHandler
    : OperationalAlertCommandHandlerBase, ICommandHandler<ResolveOperationalAlertCommand>
{
    private readonly IValidator<ResolveOperationalAlertCommand> _validator;

    public ResolveOperationalAlertCommandHandler(
        IOperationalAlertRepository alerts, IAdminAuditLogger audit, ICurrentUserService currentUser,
        IDateTimeProvider clock, IUnitOfWork unitOfWork, IValidator<ResolveOperationalAlertCommand> validator)
        : base(alerts, audit, currentUser, clock, unitOfWork) => _validator = validator;

    public async Task HandleAsync(ResolveOperationalAlertCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var (alert, adminId) = await LoadAsync(command.AlertId, cancellationToken);
        EnsureNoteForCriticalAlert(alert, command.Note);
        alert.Resolve(adminId, command.Note, Clock.UtcNow);
        Alerts.Update(alert);
        await Audit.LogAsync(
            AdminAuditAction.OperationalAlertResolved, AuditedEntityType.OperationalAlert,
            alert.Id.ToString(), alert.Title, $"Alerta '{alert.Title}' resolvido.",
            metadata: command.Note is null ? null : new { note = command.Note },
            cancellationToken: cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class IgnoreOperationalAlertCommandHandler
    : OperationalAlertCommandHandlerBase, ICommandHandler<IgnoreOperationalAlertCommand>
{
    private readonly IValidator<IgnoreOperationalAlertCommand> _validator;

    public IgnoreOperationalAlertCommandHandler(
        IOperationalAlertRepository alerts, IAdminAuditLogger audit, ICurrentUserService currentUser,
        IDateTimeProvider clock, IUnitOfWork unitOfWork, IValidator<IgnoreOperationalAlertCommand> validator)
        : base(alerts, audit, currentUser, clock, unitOfWork) => _validator = validator;

    public async Task HandleAsync(IgnoreOperationalAlertCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);
        var (alert, adminId) = await LoadAsync(command.AlertId, cancellationToken);
        EnsureNoteForCriticalAlert(alert, command.Note);
        alert.Ignore(adminId, command.Note, Clock.UtcNow);
        Alerts.Update(alert);
        await Audit.LogAsync(
            AdminAuditAction.OperationalAlertIgnored, AuditedEntityType.OperationalAlert,
            alert.Id.ToString(), alert.Title, $"Alerta '{alert.Title}' ignorado.",
            metadata: command.Note is null ? null : new { note = command.Note },
            cancellationToken: cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
    }
}
