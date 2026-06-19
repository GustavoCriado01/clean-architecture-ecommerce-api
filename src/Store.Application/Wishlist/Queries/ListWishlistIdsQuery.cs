using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Wishlist.Queries;

/// <summary>Ids dos produtos favoritados pelo cliente (para marcar cards no front).</summary>
public sealed record ListWishlistIdsQuery(Guid CustomerId) : IQuery<IReadOnlyList<Guid>>;

internal sealed class ListWishlistIdsQueryHandler
    : IQueryHandler<ListWishlistIdsQuery, IReadOnlyList<Guid>>
{
    private readonly IWishlistRepository _wishlist;

    public ListWishlistIdsQueryHandler(IWishlistRepository wishlist)
    {
        _wishlist = wishlist;
    }

    public Task<IReadOnlyList<Guid>> HandleAsync(
        ListWishlistIdsQuery query,
        CancellationToken cancellationToken) =>
        _wishlist.ListProductIdsAsync(query.CustomerId, cancellationToken);
}
