using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Products.Dtos;

namespace Store.Application.Wishlist.Queries;

/// <summary>
/// Lista paginada dos produtos favoritados pelo cliente, mais recentes primeiro.
/// Todos os itens retornados têm <see cref="ProductSummaryDto.IsFavorite"/> = true.
/// </summary>
public sealed record ListWishlistQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<ProductSummaryDto>>;

internal sealed class ListWishlistQueryHandler
    : IQueryHandler<ListWishlistQuery, PagedResult<ProductSummaryDto>>
{
    private readonly IWishlistRepository _wishlist;

    public ListWishlistQueryHandler(IWishlistRepository wishlist)
    {
        _wishlist = wishlist;
    }

    public async Task<PagedResult<ProductSummaryDto>> HandleAsync(
        ListWishlistQuery query,
        CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _wishlist.ListProductsAsync(query.CustomerId, pagination, cancellationToken);

        return new PagedResult<ProductSummaryDto>(
            result.Items.Select(p => p.Adapt<ProductSummaryDto>() with { IsFavorite = true }).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
