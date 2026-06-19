using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Queries;

public sealed record GetOrderTrackingByNumberQuery(string OrderNumber) : IQuery<OrderTrackingDto>;

internal sealed class GetOrderTrackingByNumberQueryHandler
    : IQueryHandler<GetOrderTrackingByNumberQuery, OrderTrackingDto>
{
    private readonly IOrderRepository _orders;
    private readonly IQueryHandler<GetOrderTrackingQuery, OrderTrackingDto> _inner;

    public GetOrderTrackingByNumberQueryHandler(
        IOrderRepository orders,
        IQueryHandler<GetOrderTrackingQuery, OrderTrackingDto> inner)
    {
        _orders = orders;
        _inner = inner;
    }

    public async Task<OrderTrackingDto> HandleAsync(
        GetOrderTrackingByNumberQuery query,
        CancellationToken cancellationToken)
    {
        var order = await _orders.GetByOrderNumberAsync(query.OrderNumber, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), query.OrderNumber);

        return await _inner.HandleAsync(new GetOrderTrackingQuery(order.Id), cancellationToken);
    }
}
