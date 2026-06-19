using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Products.Dtos;

namespace Store.Application.Products.Queries;

/// <summary>
/// Busca administrativa de produtos (ADR-038). Diferente da busca pública, permite
/// filtrar por estado de delete lógico (ativos/inativos/removidos/todos). Só é
/// exposta em endpoint autenticado com permissão; nunca na Store.
/// </summary>
public sealed record SearchProductsForAdminQuery(
    string? Term = null,
    Guid? CategoryId = null,
    bool? IsActive = null,
    SoftDeleteScope Scope = SoftDeleteScope.NotDeleted,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<ProductSummaryDto>>;

internal sealed class SearchProductsForAdminQueryHandler
    : IQueryHandler<SearchProductsForAdminQuery, PagedResult<ProductSummaryDto>>
{
    private readonly IProductRepository _products;
    private readonly IWishlistRepository _wishlist;
    private readonly IInventoryReservationRepository _reservations;
    private readonly ICurrentUserService _currentUser;

    public SearchProductsForAdminQueryHandler(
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

    public async Task<PagedResult<ProductSummaryDto>> HandleAsync(
        SearchProductsForAdminQuery query,
        CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _products.SearchForAdminAsync(
            query.Term, query.CategoryId, query.IsActive, query.Scope, pagination, cancellationToken);

        var items = await ProductFavoriteMapper.ToSummariesAsync(
            result.Items, _wishlist, _reservations, _currentUser, cancellationToken);

        return new PagedResult<ProductSummaryDto>(items, result.Page, result.PageSize, result.TotalCount);
    }
}
