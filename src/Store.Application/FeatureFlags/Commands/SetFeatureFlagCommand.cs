using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Operations;
using Store.Domain.Auditing;
using Store.Domain.Configuration;
using Store.Domain.Operations;

namespace Store.Application.FeatureFlags.Commands;

/// <summary>Liga/desliga uma feature flag (ADR-046). Crítica exige motivo; tudo é auditado.</summary>
public sealed record SetFeatureFlagCommand(string Key, bool IsEnabled, string? Reason) : ICommand;

internal sealed class SetFeatureFlagCommandValidator : AbstractValidator<SetFeatureFlagCommand>
{
    public SetFeatureFlagCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

internal sealed class SetFeatureFlagCommandHandler : ICommandHandler<SetFeatureFlagCommand>
{
    private readonly IFeatureFlagRepository _flags;
    private readonly IFeatureFlagService _flagService;
    private readonly IOperationalAlertService _alerts;
    private readonly IAdminAuditLogger _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetFeatureFlagCommand> _validator;

    public SetFeatureFlagCommandHandler(
        IFeatureFlagRepository flags,
        IFeatureFlagService flagService,
        IOperationalAlertService alerts,
        IAdminAuditLogger audit,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<SetFeatureFlagCommand> validator)
    {
        _flags = flags;
        _flagService = flagService;
        _alerts = alerts;
        _audit = audit;
        _currentUser = currentUser;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SetFeatureFlagCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        // ADR-048: flags marcadas como "Planejada/Futuro" não têm efeito real nesta
        // versão. Bloqueamos a alteração no servidor (o Admin já desabilita o toggle)
        // para nunca dar a impressão de que ligar/desligar muda algo.
        if (!FeatureFlagCatalog.IsImplemented(command.Key))
        {
            throw new BusinessRuleException(
                "Esta funcionalidade está planejada e ainda não tem efeito nesta versão. " +
                "Ela não pode ser ligada ou desligada por enquanto.",
                "feature_not_implemented");
        }

        var flag = await _flags.GetByKeyAsync(command.Key, cancellationToken)
            ?? throw new NotFoundException(nameof(FeatureFlag), command.Key);

        var before = flag.IsEnabled;
        var changed = flag.Change(command.IsEnabled, command.Reason, adminId, _clock.UtcNow);
        if (!changed)
            return; // idempotente: nada a fazer

        _flags.Update(flag);

        await _audit.LogAsync(
            AdminAuditAction.FeatureFlagChanged,
            AuditedEntityType.FeatureFlag,
            flag.Key,
            flag.Name,
            $"Feature flag \"{flag.Key}\" alterada de {before} para {flag.IsEnabled}.",
            before: new { IsEnabled = before },
            after: new { flag.IsEnabled },
            metadata: new { flag.Category, flag.IsCritical, command.Reason },
            cancellationToken: cancellationToken);

        // Alerta operacional para flags CRÍTICAS (ADR-046): "operação degradada" =
        // kill switch desligado (ou modo manutenção LIGADO). Religar resolve o alerta.
        if (flag.IsCritical)
        {
            var dedupKey = $"FeatureFlagDisabled:{flag.Key}";
            var degraded = IsMaintenance(flag.Key) ? flag.IsEnabled : !flag.IsEnabled;
            if (degraded)
            {
                await _alerts.RaiseAsync(new OperationalAlertRequest(
                    OperationalAlertType.FeatureFlagDisabled,
                    OperationalAlertSeverity.Warning,
                    dedupKey,
                    $"Controle operacional ativo: {flag.Name}",
                    $"A flag \"{flag.Key}\" foi alterada para um estado degradado por configuração operacional." +
                    (string.IsNullOrWhiteSpace(command.Reason) ? string.Empty : $" Motivo: {command.Reason}."),
                    Source: "FeatureFlag",
                    EntityType: nameof(FeatureFlag),
                    EntityId: flag.Key),
                    cancellationToken);
            }
            else
            {
                await _alerts.ResolveByDedupKeyAsync(dedupKey, "Flag religada / estado normal restaurado.", cancellationToken);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Propaga imediatamente neste processo (outros processos expiram pelo TTL).
        _flagService.InvalidateCache();
    }

    private static bool IsMaintenance(string key) =>
        string.Equals(key, FeatureFlagKeys.Store.MaintenanceModeEnabled, StringComparison.OrdinalIgnoreCase);
}
