using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Orders;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OrderStatusHistoryRepository : IOrderStatusHistoryRepository
{
    private readonly StoreDbContext _db;

    public OrderStatusHistoryRepository(StoreDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<OrderStatusHistoryEntry>> ListByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        return await _db.OrderStatusHistory
            .Where(h => h.OrderId == orderId)
            .OrderBy(h => h.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(OrderStatusHistoryEntry entry) => _db.OrderStatusHistory.Add(entry);
}
