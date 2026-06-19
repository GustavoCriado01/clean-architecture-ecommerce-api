using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Settings;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class StoreSettingsRepository : IStoreSettingsRepository
{
    private readonly StoreDbContext _db;

    public StoreSettingsRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<StoreSettings?> GetAsync(CancellationToken cancellationToken) =>
        _db.StoreSettings.FirstOrDefaultAsync(cancellationToken);

    public void Add(StoreSettings settings) => _db.StoreSettings.Add(settings);
}
