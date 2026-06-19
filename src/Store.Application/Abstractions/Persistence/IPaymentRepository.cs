using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Application.Abstractions.Persistence;

public interface IPaymentRepository
{
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the most recent payment for the given order, or null if none
    /// exists. An order can have at most one active payment in practice
    /// (Pending → Approved/Refused/Refunded), so "most recent" is unambiguous.
    /// </summary>
    Task<Payment?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Pagamento ATIVO do pedido (ADR-040): qualquer status que não seja terminal de
    /// falha (Refused/Canceled). Usado para impedir múltiplos pagamentos ativos por
    /// pedido — repetir o create retorna o existente.
    /// </summary>
    Task<Payment?> GetActiveByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    Task<PagedResult<Payment>> SearchAsync(
        PaymentFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>
    /// Pagamentos pendentes marcados para reconciliação (ADR-039) — cobrança incerta
    /// aguardando consulta ao provider.
    /// </summary>
    Task<IReadOnlyList<Payment>> GetReconciliationPendingAsync(
        int batchSize,
        CancellationToken cancellationToken);

    void Add(Payment payment);
    void Update(Payment payment);
}
