using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Products.Dtos;

namespace Store.Application.Products.Queries;

public sealed record ListProductsQuery(int Page = 1, int PageSize = 20) : IQuery<PagedResult<ProductSummaryDto>>;

internal sealed class ListProductsQueryHandler : IQueryHandler<ListProductsQuery, PagedResult<ProductSummaryDto>>
{
    private readonly IProductRepository _products;

    public ListProductsQueryHandler(IProductRepository products)
    {
        _products = products;
    }

    public async Task<PagedResult<ProductSummaryDto>> HandleAsync(ListProductsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _products.ListAsync(pagination, cancellationToken);

        return new PagedResult<ProductSummaryDto>(
            result.Items.Select(p => p.Adapt<ProductSummaryDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
