using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Configuration;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class FeatureFlagRepository : IFeatureFlagRepository
{
    private readonly StoreDbContext _db;

    public FeatureFlagRepository(StoreDbContext db) => _db = db;

    public void Add(FeatureFlag flag) => _db.FeatureFlags.Add(flag);

    public void Update(FeatureFlag flag) => _db.FeatureFlags.Update(flag);

    public Task<FeatureFlag?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        _db.FeatureFlags.FirstOrDefaultAsync(f => f.Key == key, cancellationToken);

    public async Task<IReadOnlyList<FeatureFlag>> ListAsync(CancellationToken cancellationToken) =>
        await _db.FeatureFlags.AsNoTracking().ToListAsync(cancellationToken);
}
