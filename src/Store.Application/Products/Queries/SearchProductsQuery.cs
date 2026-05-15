using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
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

    public SearchProductsQueryHandler(IProductRepository products)
    {
        _products = products;
    }

    public async Task<PagedResult<ProductSummaryDto>> HandleAsync(SearchProductsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _products.SearchAsync(query.Term, query.CategoryId, query.IsActive, pagination, cancellationToken);

        return new PagedResult<ProductSummaryDto>(
            result.Items.Select(p => p.Adapt<ProductSummaryDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
