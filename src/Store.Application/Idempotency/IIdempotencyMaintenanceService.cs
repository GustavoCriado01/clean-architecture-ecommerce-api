namespace Store.Application.Idempotency;

/// <summary>
/// Manutenção dos registros de idempotência (ADR-040). Usada pelo Worker para
/// limpar registros expirados — nunca remove os que ainda estão em processamento.
/// </summary>
public interface IIdempotencyMaintenanceService
{
    Task<int> CleanupExpiredAsync(int batchSize, CancellationToken cancellationToken);
}
