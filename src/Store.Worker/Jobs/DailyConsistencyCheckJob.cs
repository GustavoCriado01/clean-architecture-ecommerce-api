using Hangfire;
using Microsoft.Extensions.Logging;
using Store.Application.FeatureFlags;
using Store.Application.Observability;
using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>
/// Job diário de consistência (ADR-043): rede de segurança que reexecuta rotinas
/// idempotentes e detecta/escala inconsistências não cobertas pelos jobs rápidos.
/// Auto-corrige só o seguro; o resto vira issue/alerta. Suporta DryRun por config.
/// </summary>
public sealed class DailyConsistencyCheckJob
{
    private readonly IConsistencyCheckService _service;
    private readonly IFeatureFlagService _featureFlags;
    private readonly ILogger<DailyConsistencyCheckJob> _logger;

    public DailyConsistencyCheckJob(
        IConsistencyCheckService service, IFeatureFlagService featureFlags, ILogger<DailyConsistencyCheckJob> logger)
    {
        _service = service;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    // ADR-043: sem execuções concorrentes — o catch-all toca pedidos/pagamentos/reservas.
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Kill switch operacional do job (ADR-046/048).
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Jobs.ConsistencyCheckEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.JobSkippedByFlag, "Job pulado por feature flag desligada.",
                LogFields.FlagKey, FeatureFlagKeys.Jobs.ConsistencyCheckEnabled);
            return;
        }
        await _service.RunAsync(cancellationToken);
    }
}
