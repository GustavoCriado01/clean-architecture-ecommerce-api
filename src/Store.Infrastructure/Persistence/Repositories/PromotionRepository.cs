using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Promotions;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class PromotionRepository : IPromotionRepository
{
    private readonly StoreDbContext _db;

    public PromotionRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<StorefrontBanner?> GetBannerAsync(Guid id, CancellationToken cancellationToken) =>
        _db.StorefrontBanners.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StorefrontBanner>> ListBannersAsync(CancellationToken cancellationToken) =>
        await _db.StorefrontBanners
            .AsNoTracking()
            .OrderBy(b => b.Placement)
            .ThenBy(b => b.SortOrder)
            .ThenByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StorefrontBanner>> ListActiveBannersAsync(DateTime now, CancellationToken cancellationToken) =>
        await _db.StorefrontBanners
            .AsNoTracking()
            .Where(b => b.IsEnabled
                && (b.StartsAt == null || b.StartsAt <= now)
                && (b.EndsAt == null || b.EndsAt >= now))
            .OrderBy(b => b.Placement)
            .ThenBy(b => b.SortOrder)
            .ThenByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

    public void AddBanner(StorefrontBanner banner) => _db.StorefrontBanners.Add(banner);

    public void RemoveBanner(StorefrontBanner banner) => _db.StorefrontBanners.Remove(banner);

    public async Task<IReadOnlyList<FeaturedProduct>> ListFeaturedAsync(CancellationToken cancellationToken) =>
        await _db.FeaturedProducts
            .OrderBy(f => f.Section)
            .ThenBy(f => f.SortOrder)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FeaturedProduct>> ListFeaturedBySectionAsync(
        FeaturedSection section, CancellationToken cancellationToken) =>
        await _db.FeaturedProducts
            .Where(f => f.Section == section)
            .OrderBy(f => f.SortOrder)
            .ToListAsync(cancellationToken);

    public void AddFeatured(FeaturedProduct featured) => _db.FeaturedProducts.Add(featured);

    public void RemoveFeatured(IEnumerable<FeaturedProduct> featured) => _db.FeaturedProducts.RemoveRange(featured);
}
