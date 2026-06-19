using Store.Domain.Idempotency;

namespace Store.Application.Abstractions.Persistence;

public interface IIdempotencyRecordRepository
{
    Task<IdempotencyRecord?> GetAsync(string scope, string key, CancellationToken cancellationToken);

    /// <summary>Remove registros expirados (job de limpeza, ADR-040). Retorna a contagem.</summary>
    Task<int> DeleteExpiredAsync(DateTime now, int batchSize, CancellationToken cancellationToken);

    void Add(IdempotencyRecord record);
    void Update(IdempotencyRecord record);
    void Remove(IdempotencyRecord record);
}
