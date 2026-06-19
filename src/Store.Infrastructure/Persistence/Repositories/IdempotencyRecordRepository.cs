using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Idempotency;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class IdempotencyRecordRepository : IIdempotencyRecordRepository
{
    private readonly StoreDbContext _db;

    public IdempotencyRecordRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<IdempotencyRecord?> GetAsync(string scope, string key, CancellationToken cancellationToken) =>
        _db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Scope == scope && r.Key == key, cancellationToken);

    public async Task<int> DeleteExpiredAsync(DateTime now, int batchSize, CancellationToken cancellationToken)
    {
        // Não remove registros ainda em processamento (InProgress) — só expirados.
        var expired = await _db.IdempotencyRecords
            .Where(r => r.ExpiresAt < now && r.Status != IdempotencyStatus.InProgress)
            .OrderBy(r => r.ExpiresAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (expired.Count == 0) return 0;
        _db.IdempotencyRecords.RemoveRange(expired);
        await _db.SaveChangesAsync(cancellationToken);
        return expired.Count;
    }

    public void Add(IdempotencyRecord record) => _db.IdempotencyRecords.Add(record);
    public void Update(IdempotencyRecord record) => _db.IdempotencyRecords.Update(record);
    public void Remove(IdempotencyRecord record) => _db.IdempotencyRecords.Remove(record);
}
