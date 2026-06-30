using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Seo;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class SeoSettingRepository : ISeoSettingRepository
{
    private readonly StoreDbContext _db;

    public SeoSettingRepository(StoreDbContext db) => _db = db;

    public async Task<IReadOnlyList<SeoSetting>> ListAsync(CancellationToken cancellationToken) =>
        await _db.SeoSettings.OrderBy(s => s.PageKey).ToListAsync(cancellationToken);

    public Task<SeoSetting?> GetByPageKeyAsync(string pageKey, CancellationToken cancellationToken)
    {
        var key = pageKey.Trim().ToLowerInvariant();
        return _db.SeoSettings.FirstOrDefaultAsync(s => s.PageKey == key, cancellationToken);
    }

    public void Add(SeoSetting setting) => _db.SeoSettings.Add(setting);
}
