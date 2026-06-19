using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;

namespace Store.Application.Idempotency;

internal sealed class IdempotencyMaintenanceService : IIdempotencyMaintenanceService
{
    private readonly IIdempotencyRecordRepository _repo;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<IdempotencyMaintenanceService> _logger;

    public IdempotencyMaintenanceService(
        IIdempotencyRecordRepository repo,
        IDateTimeProvider clock,
        ILogger<IdempotencyMaintenanceService> logger)
    {
        _repo = repo;
        _clock = clock;
        _logger = logger;
    }

    public async Task<int> CleanupExpiredAsync(int batchSize, CancellationToken cancellationToken)
    {
        var removed = await _repo.DeleteExpiredAsync(_clock.UtcNow, batchSize, cancellationToken);
        if (removed > 0)
            _logger.LogInformation("Idempotência: {Count} registros expirados removidos.", removed);
        return removed;
    }
}
