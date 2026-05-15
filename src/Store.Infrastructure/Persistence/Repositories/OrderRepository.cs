using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Orders;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OrderRepository : IOrderRepository
{
    private readonly StoreDbContext _db;

    public OrderRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<bool> ExistsByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken) =>
        _db.Orders.AnyAsync(o => o.OrderNumber == orderNumber, cancellationToken);

    public async Task<PagedResult<Order>> ListByCustomerAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Orders.Where(o => o.CustomerId == customerId);
        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Order>(items, pagination.Page, pagination.Take, total);
    }

    public void Add(Order order) => _db.Orders.Add(order);

    public void Update(Order order) => _db.Orders.Update(order);
}
