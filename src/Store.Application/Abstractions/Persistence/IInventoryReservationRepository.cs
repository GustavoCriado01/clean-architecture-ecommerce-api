using Store.Domain.Inventory;

namespace Store.Application.Abstractions.Persistence;

public interface IInventoryReservationRepository
{
    /// <summary>Soma das quantidades reservadas ATIVAS de um produto.</summary>
    Task<int> GetActiveReservedQuantityAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>
    /// Soma das reservas ativas por produto, em lote (evita N+1 nas listagens).
    /// Produtos sem reserva não aparecem no dicionário.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> GetActiveReservedQuantitiesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<InventoryReservation>> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Reservas ativas já vencidas (para o job de limpeza).</summary>
    Task<IReadOnlyList<InventoryReservation>> GetExpiredActiveAsync(
        DateTime now,
        int batchSize,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lock pessimista (SELECT ... FOR UPDATE) nas linhas dos produtos informados.
    /// Deve rodar dentro de uma transação — serializa a criação de reservas
    /// concorrentes para o mesmo produto.
    /// </summary>
    Task LockProductsForUpdateAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    void Add(InventoryReservation reservation);

    void Update(InventoryReservation reservation);
}
