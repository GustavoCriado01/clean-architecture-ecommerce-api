using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Wishlist.Queries;

/// <summary>Indica se um produto está favoritado pelo cliente.</summary>
public sealed record ExistsWishlistItemQuery(Guid CustomerId, Guid ProductId) : IQuery<bool>;

internal sealed class ExistsWishlistItemQueryHandler : IQueryHandler<ExistsWishlistItemQuery, bool>
{
    private readonly IWishlistRepository _wishlist;

    public ExistsWishlistItemQueryHandler(IWishlistRepository wishlist)
    {
        _wishlist = wishlist;
    }

    public Task<bool> HandleAsync(ExistsWishlistItemQuery query, CancellationToken cancellationToken) =>
        _wishlist.ExistsAsync(query.CustomerId, query.ProductId, cancellationToken);
}
