using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Products.Dtos;
using Store.Domain.Products;

namespace Store.Application.Products.Queries;

public sealed record GetProductByIdQuery(Guid ProductId) : IQuery<ProductDto>;

internal sealed class GetProductByIdQueryHandler : IQueryHandler<GetProductByIdQuery, ProductDto>
{
    private readonly IProductRepository _products;
    private readonly IWishlistRepository _wishlist;
    private readonly IInventoryReservationRepository _reservations;
    private readonly ICurrentUserService _currentUser;

    public GetProductByIdQueryHandler(
        IProductRepository products,
        IWishlistRepository wishlist,
        IInventoryReservationRepository reservations,
        ICurrentUserService currentUser)
    {
        _products = products;
        _wishlist = wishlist;
        _reservations = reservations;
        _currentUser = currentUser;
    }

    public async Task<ProductDto> HandleAsync(GetProductByIdQuery query, CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(query.ProductId, cancellationToken);
        // Delete lógico (ADR-038): produto removido não é exposto (Store e detalhe
        // admin). O Admin gerencia removidos pela listagem com filtro + restore.
        if (product is null || product.IsDeleted)
            throw new NotFoundException(nameof(Product), query.ProductId);

        var isFavorite = await ProductFavoriteMapper.IsFavoriteAsync(
            product.Id, _wishlist, _currentUser, cancellationToken);
        var (reserved, available) = await ProductFavoriteMapper.ReservedAvailableAsync(
            product, _reservations, cancellationToken);

        return product.Adapt<ProductDto>() with
        {
            IsFavorite = isFavorite,
            ReservedStock = reserved,
            AvailableStock = available,
        };
    }
}
