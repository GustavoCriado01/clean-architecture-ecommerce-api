using Hangfire;
using Microsoft.Extensions.Logging;
using Store.Application.FeatureFlags;
using Store.Application.Observability;
using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>Varre as fontes operacionais e emite/atualiza alertas (ADR-041).</summary>
public sealed class DetectOperationalAlertsJob
{
    private const int BatchSize = 200;

    private readonly IOperationalAlertDetectionService _service;
    private readonly IFeatureFlagService _featureFlags;
    private readonly ILogger<DetectOperationalAlertsJob> _logger;

    public DetectOperationalAlertsJob(
        IOperationalAlertDetectionService service, IFeatureFlagService featureFlags, ILogger<DetectOperationalAlertsJob> logger)
    {
        _service = service;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Kill switch operacional do job (ADR-046/048).
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Jobs.OperationalAlertsDetectionEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.JobSkippedByFlag, "Job pulado por feature flag desligada.",
                LogFields.FlagKey, FeatureFlagKeys.Jobs.OperationalAlertsDetectionEnabled);
            return;
        }
        await _service.DetectAsync(BatchSize, cancellationToken);
    }
}
