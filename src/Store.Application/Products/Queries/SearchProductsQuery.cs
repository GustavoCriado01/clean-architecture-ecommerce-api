using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Products.Dtos;

namespace Store.Application.Products.Queries;

public sealed record SearchProductsQuery(
    string? Term = null,
    Guid? CategoryId = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<ProductSummaryDto>>;

internal sealed class SearchProductsQueryHandler : IQueryHandler<SearchProductsQuery, PagedResult<ProductSummaryDto>>
{
    private readonly IProductRepository _products;
    private readonly IWishlistRepository _wishlist;
    private readonly IInventoryReservationRepository _reservations;
    private readonly ICurrentUserService _currentUser;
    private readonly IReviewRepository _reviews;

    public SearchProductsQueryHandler(
        IProductRepository products,
        IWishlistRepository wishlist,
        IInventoryReservationRepository reservations,
        ICurrentUserService currentUser,
        IReviewRepository reviews)
    {
        _products = products;
        _wishlist = wishlist;
        _reservations = reservations;
        _currentUser = currentUser;
        _reviews = reviews;
    }

    public async Task<PagedResult<ProductSummaryDto>> HandleAsync(SearchProductsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _products.SearchAsync(query.Term, query.CategoryId, query.IsActive, pagination, cancellationToken);

        var items = await ProductFavoriteMapper.ToSummariesAsync(
            result.Items, _wishlist, _reservations, _currentUser, cancellationToken, _reviews);

        return new PagedResult<ProductSummaryDto>(items, result.Page, result.PageSize, result.TotalCount);
    }
}
