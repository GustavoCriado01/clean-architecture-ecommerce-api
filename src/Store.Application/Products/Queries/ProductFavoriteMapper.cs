using Mapster;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Products.Dtos;
using Store.Domain.Products;

namespace Store.Application.Products.Queries;

/// <summary>
/// Mapeia produtos para DTOs preenchendo, em lote (sem N+1):
///  - <c>ReservedStock</c>/<c>AvailableStock</c> (reservas ativas de estoque);
///  - <c>IsFavorite</c> quando há cliente autenticado.
/// </summary>
internal static class ProductFavoriteMapper
{
    public static async Task<List<ProductSummaryDto>> ToSummariesAsync(
        IReadOnlyList<Product> products,
        IWishlistRepository wishlist,
        IInventoryReservationRepository reservations,
        ICurrentUserService currentUser,
        CancellationToken cancellationToken,
        IReviewRepository? reviews = null)
    {
        var summaries = products.Select(p => p.Adapt<ProductSummaryDto>()).ToList();
        if (summaries.Count == 0)
            return summaries;

        var ids = products.Select(p => p.Id).ToArray();

        // Avaliações (ADR-053): média/contagem em lote para estrelas no card.
        if (reviews is not null)
        {
            var aggregates = await reviews.GetAggregatesAsync(ids, cancellationToken);
            for (var i = 0; i < summaries.Count; i++)
                if (aggregates.TryGetValue(summaries[i].Id, out var a))
                    summaries[i] = summaries[i] with
                    {
                        RatingAverage = Math.Round(a.Average, 2),
                        RatingCount = a.Count,
                    };
        }

        // Estoque disponível = físico − reservas ativas (sempre preenchido).
        var reserved = await reservations.GetActiveReservedQuantitiesAsync(ids, cancellationToken);
        for (var i = 0; i < summaries.Count; i++)
        {
            var r = reserved.TryGetValue(summaries[i].Id, out var q) ? q : 0;
            summaries[i] = summaries[i] with
            {
                ReservedStock = r,
                AvailableStock = Math.Max(0, summaries[i].Stock - r),
            };
        }

        // Favoritos (apenas quando autenticado).
        var customerId = currentUser.UserId;
        if (customerId is not null)
        {
            var favorited = await wishlist.GetFavoritedProductIdsAsync(customerId.Value, ids, cancellationToken);
            if (favorited.Count > 0)
                for (var i = 0; i < summaries.Count; i++)
                    if (favorited.Contains(summaries[i].Id))
                        summaries[i] = summaries[i] with { IsFavorite = true };
        }

        return summaries;
    }

    public static async Task<bool> IsFavoriteAsync(
        Guid productId,
        IWishlistRepository wishlist,
        ICurrentUserService currentUser,
        CancellationToken cancellationToken)
    {
        var customerId = currentUser.UserId;
        if (customerId is null)
            return false;

        return await wishlist.ExistsAsync(customerId.Value, productId, cancellationToken);
    }

    public static async Task<(int Reserved, int Available)> ReservedAvailableAsync(
        Product product,
        IInventoryReservationRepository reservations,
        CancellationToken cancellationToken)
    {
        var reserved = await reservations.GetActiveReservedQuantityAsync(product.Id, cancellationToken);
        return (reserved, Math.Max(0, product.Stock - reserved));
    }
}
