using Store.Domain.Promotions;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Persistência do módulo Promoções: banners da vitrine (hero/faixas/modal) e
/// curadoria de produtos das seções da home.
/// </summary>
public interface IPromotionRepository
{
    // ---- Banners ----
    Task<StorefrontBanner?> GetBannerAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>Todos os banners (admin), ordenados por placement e ordem.</summary>
    Task<IReadOnlyList<StorefrontBanner>> ListBannersAsync(CancellationToken cancellationToken);
    /// <summary>Banners ativos agora (storefront público).</summary>
    Task<IReadOnlyList<StorefrontBanner>> ListActiveBannersAsync(DateTime now, CancellationToken cancellationToken);
    void AddBanner(StorefrontBanner banner);
    void RemoveBanner(StorefrontBanner banner);

    // ---- Curadoria de seções ----
    Task<IReadOnlyList<FeaturedProduct>> ListFeaturedAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<FeaturedProduct>> ListFeaturedBySectionAsync(FeaturedSection section, CancellationToken cancellationToken);
    void AddFeatured(FeaturedProduct featured);
    void RemoveFeatured(IEnumerable<FeaturedProduct> featured);
}
