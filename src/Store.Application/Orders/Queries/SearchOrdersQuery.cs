using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Queries;

public sealed record SearchOrdersQuery(
    OrderStatus? Status = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    Guid? CustomerId = null,
    string? OrderNumber = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<OrderSummaryDto>>;

internal sealed class SearchOrdersQueryHandler
    : IQueryHandler<SearchOrdersQuery, PagedResult<OrderSummaryDto>>
{
    private readonly IOrderRepository _orders;

    public SearchOrdersQueryHandler(IOrderRepository orders)
    {
        _orders = orders;
    }

    public async Task<PagedResult<OrderSummaryDto>> HandleAsync(
        SearchOrdersQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new OrderFilters(
            query.Status,
            query.DateFrom,
            query.DateTo,
            query.CustomerId,
            query.OrderNumber);
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _orders.SearchAsync(filters, pagination, cancellationToken);

        return new PagedResult<OrderSummaryDto>(
            result.Items.Select(o => o.Adapt<OrderSummaryDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
