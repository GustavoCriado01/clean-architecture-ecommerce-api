using Store.Application.Common;
using Store.Domain.Orders;

namespace Store.Application.Abstractions.Persistence;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken);
    Task<PagedResult<Order>> ListByCustomerAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    void Add(Order order);
    void Update(Order order);
}
