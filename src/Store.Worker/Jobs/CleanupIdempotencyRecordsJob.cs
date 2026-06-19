using Hangfire;
using Microsoft.Extensions.Logging;
using Store.Application.FeatureFlags;
using Store.Application.Idempotency;
using Store.Application.Observability;

namespace Store.Worker.Jobs;

/// <summary>Remove registros de idempotência expirados (ADR-040, TTL configurável).</summary>
public sealed class CleanupIdempotencyRecordsJob
{
    private const int BatchSize = 500;

    private readonly IIdempotencyMaintenanceService _service;
    private readonly IFeatureFlagService _featureFlags;
    private readonly ILogger<CleanupIdempotencyRecordsJob> _logger;

    public CleanupIdempotencyRecordsJob(
        IIdempotencyMaintenanceService service, IFeatureFlagService featureFlags, ILogger<CleanupIdempotencyRecordsJob> logger)
    {
        _service = service;
        _featureFlags = featureFlags;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Kill switch operacional do job (ADR-046/048).
        if (!await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Jobs.IdempotencyCleanupEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.JobSkippedByFlag, "Job pulado por feature flag desligada.",
                LogFields.FlagKey, FeatureFlagKeys.Jobs.IdempotencyCleanupEnabled);
            return;
        }
        await _service.CleanupExpiredAsync(BatchSize, cancellationToken);
    }
}
