using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Products.Dtos;
using Store.Application.Products.Queries;
using Store.Application.Promotions.Dtos;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Queries;

/// <summary>
/// Curadoria das seções da home resolvida em resumos de produto (nome/preço/imagem),
/// na ordem definida pelo admin. Produtos que deixaram de existir/ficaram inativos
/// são silenciosamente omitidos. Seção vazia → storefront usa o automático.
/// </summary>
public sealed record GetFeaturedSectionsQuery : IQuery<FeaturedSectionsDto>;

internal sealed class GetFeaturedSectionsQueryHandler
    : IQueryHandler<GetFeaturedSectionsQuery, FeaturedSectionsDto>
{
    private readonly IPromotionRepository _promotions;
    private readonly IProductRepository _products;
    private readonly IWishlistRepository _wishlist;
    private readonly IInventoryReservationRepository _reservations;
    private readonly ICurrentUserService _currentUser;
    private readonly IReviewRepository _reviews;

    public GetFeaturedSectionsQueryHandler(
        IPromotionRepository promotions,
        IProductRepository products,
        IWishlistRepository wishlist,
        IInventoryReservationRepository reservations,
        ICurrentUserService currentUser,
        IReviewRepository reviews)
    {
        _promotions = promotions;
        _products = products;
        _wishlist = wishlist;
        _reservations = reservations;
        _currentUser = currentUser;
        _reviews = reviews;
    }

    public async Task<FeaturedSectionsDto> HandleAsync(GetFeaturedSectionsQuery query, CancellationToken cancellationToken)
    {
        var featured = await _promotions.ListFeaturedAsync(cancellationToken);
        if (featured.Count == 0)
            return new FeaturedSectionsDto([], []);

        var ids = featured.Select(f => f.ProductId).Distinct().ToList();
        var products = await _products.GetByIdsAsync(ids, cancellationToken);
        var visible = products.Where(p => p.IsActive && !p.IsDeleted).ToList();

        var summaries = await ProductFavoriteMapper.ToSummariesAsync(
            visible, _wishlist, _reservations, _currentUser, cancellationToken, _reviews);
        var byId = summaries.ToDictionary(s => s.Id);

        return new FeaturedSectionsDto(
            Offers: Resolve(FeaturedSection.Offers),
            Featured: Resolve(FeaturedSection.Featured));

        IReadOnlyList<ProductSummaryDto> Resolve(FeaturedSection section) =>
            featured
                .Where(f => f.Section == section)
                .OrderBy(f => f.SortOrder)
                .Select(f => byId.TryGetValue(f.ProductId, out var s) ? s : null)
                .Where(s => s is not null)
                .Select(s => s!)
                .ToList();
    }
}
