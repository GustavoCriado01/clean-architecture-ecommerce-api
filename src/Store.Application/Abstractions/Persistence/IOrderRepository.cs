using Store.Application.Common;
using Store.Domain.Orders;

namespace Store.Application.Abstractions.Persistence;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Order?> GetByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken);
    Task<bool> ExistsByOrderNumberAsync(string orderNumber, CancellationToken cancellationToken);
    Task<PagedResult<Order>> ListByCustomerAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    Task<PagedResult<Order>> SearchAsync(
        OrderFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    /// <summary>
    /// Pedidos em <see cref="OrderStatus.AwaitingPayment"/> criados antes do
    /// <paramref name="cutoff"/> — candidatos a expiração por timeout de pagamento.
    /// </summary>
    Task<IReadOnlyList<Order>> GetExpirableAwaitingPaymentAsync(
        DateTime cutoff, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Pedidos "presos" em status intermediário (Paid/Preparing/AwaitingInvoice/
    /// InvoiceIssued) cuja última transição de status é anterior ao
    /// <paramref name="cutoff"/> — candidatos a issue OrderStuck.
    /// </summary>
    Task<IReadOnlyList<Order>> GetStuckAsync(
        DateTime cutoff, int batchSize, CancellationToken cancellationToken);

    void Add(Order order);
    void Update(Order order);
}
