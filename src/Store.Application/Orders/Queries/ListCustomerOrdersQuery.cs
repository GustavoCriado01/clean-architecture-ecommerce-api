using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Orders.Dtos;

namespace Store.Application.Orders.Queries;

public sealed record ListCustomerOrdersQuery(
    Guid CustomerId,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<OrderSummaryDto>>;

internal sealed class ListCustomerOrdersQueryHandler : IQueryHandler<ListCustomerOrdersQuery, PagedResult<OrderSummaryDto>>
{
    private readonly IOrderRepository _orders;

    public ListCustomerOrdersQueryHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<PagedResult<OrderSummaryDto>> HandleAsync(ListCustomerOrdersQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _orders.ListByCustomerAsync(query.CustomerId, pagination, cancellationToken);

        return new PagedResult<OrderSummaryDto>(
            result.Items.Select(o => o.Adapt<OrderSummaryDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
