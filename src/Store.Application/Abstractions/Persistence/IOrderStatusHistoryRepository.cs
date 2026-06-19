using Store.Domain.Orders;

namespace Store.Application.Abstractions.Persistence;

public interface IOrderStatusHistoryRepository
{
    Task<IReadOnlyList<OrderStatusHistoryEntry>> ListByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken);

    void Add(OrderStatusHistoryEntry entry);
}
