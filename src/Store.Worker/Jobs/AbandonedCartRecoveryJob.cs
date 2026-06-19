using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Services;
using Store.Application.FeatureFlags;
using Store.Application.Observability;

namespace Store.Worker.Jobs;

/// <summary>
/// Job recorrente (a cada 30 min) que dispara o motor de recuperação de carrinho
/// abandonado: identifica carrinhos elegíveis, cria o registro de recuperação e
/// enfileira o e-mail. A orquestração/idempotência fica na Application
/// (<see cref="IAbandonedCartRecoveryService"/>); aqui é só o gatilho do Worker.
/// </summary>
public sealed class AbandonedCartRecoveryJob
{
    private readonly IAbandonedCartRecoveryService _service;
    private readonly IFeatureFlagService _featureFlags;
    private readonly ILogger<AbandonedCartRecoveryJob> _logger;

    public AbandonedCartRecoveryJob(
        IAbandonedCartRecoveryService service, IFeatureFlagService featureFlags, ILogger<AbandonedCartRecoveryJob> logger)
    {
        _service = service;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Kill switch operacional do job (ADR-046/048): desligar a flag pausa o job.
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Jobs.AbandonedCartRecoveryEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.JobSkippedByFlag, "Job pulado por feature flag desligada.",
                LogFields.FlagKey, FeatureFlagKeys.Jobs.AbandonedCartRecoveryEnabled);
            return;
        }
        await _service.ProcessAbandonedCartsAsync(cancellationToken);
    }
}
