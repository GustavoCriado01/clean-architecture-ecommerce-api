using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Queries;

public sealed record GetOrderTrackingQuery(Guid OrderId) : IQuery<OrderTrackingDto>;

internal sealed class GetOrderTrackingQueryHandler : IQueryHandler<GetOrderTrackingQuery, OrderTrackingDto>
{
    private readonly IOrderRepository _orders;
    private readonly IOrderStatusHistoryRepository _history;
    private readonly ICustomerRepository _customers;
    private readonly ITrackingProvider _trackingProvider;

    public GetOrderTrackingQueryHandler(
        IOrderRepository orders,
        IOrderStatusHistoryRepository history,
        ICustomerRepository customers,
        ITrackingProvider trackingProvider)
    {
        _orders = orders;
        _history = history;
        _customers = customers;
        _trackingProvider = trackingProvider;
    }

    public async Task<OrderTrackingDto> HandleAsync(GetOrderTrackingQuery query, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(query.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), query.OrderId);

        var entries = await _history.ListByOrderIdAsync(order.Id, cancellationToken);

        // 1 lookup batch (sem N+1). Admin e Customer compartilham a tabela
        // Customers — Role apenas decide o tratamento visual no front.
        var actorIds = entries
            .Where(h => h.ChangedByUserId.HasValue)
            .Select(h => h.ChangedByUserId!.Value);
        var names = await _customers.GetNamesByIdsAsync(actorIds, cancellationToken);

        var historyDtos = entries
            .Select(h => new OrderStatusHistoryDto(
                h.Id,
                h.PreviousStatus,
                h.NewStatus,
                h.ChangedByUserId,
                h.ChangedByRole,
                h.ChangedByUserId.HasValue && names.TryGetValue(h.ChangedByUserId.Value, out var name)
                    ? name
                    : null,
                h.Reason,
                h.CreatedAt))
            .ToList();

        TrackingInfo? tracking = null;
        if (!string.IsNullOrWhiteSpace(order.TrackingCode))
            tracking = await _trackingProvider.GetAsync(order.TrackingCode, cancellationToken);

        return new OrderTrackingDto(
            order.Id,
            order.OrderNumber,
            order.CustomerId,
            order.Status,
            order.TrackingCode,
            order.CreatedAt,
            historyDtos,
            tracking);
    }
}
