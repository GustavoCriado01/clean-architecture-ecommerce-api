using Store.Domain.Products;

namespace Store.Application.Inventory;

/// <summary>
/// Orquestra o ciclo de vida das reservas de estoque e registra os movimentos
/// correspondentes no livro-razão. Os métodos que participam de um caso de uso
/// maior apenas encenam as mudanças (o caller chama SaveChanges);
/// <see cref="ExpireReservationsAsync"/> é operação própria e salva.
/// </summary>
public interface IInventoryReservationService
{
    Task CreateReservationsForOrderAsync(
        Guid orderId,
        Guid customerId,
        string orderNumber,
        IReadOnlyList<(Product Product, int Quantity)> items,
        CancellationToken cancellationToken);

    Task ConsumeReservationsAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// True se o pedido ainda tem reservas ATIVAS (não consumidas/expiradas/liberadas).
    /// Usado pela camada de resiliência para decidir se um pagamento aprovado pode
    /// seguir o caminho feliz (reserva válida) ou é uma aprovação tardia (ADR-034).
    /// </summary>
    Task<bool> HasActiveReservationsAsync(Guid orderId, CancellationToken cancellationToken);

    Task ReleaseReservationsAsync(Guid orderId, string? orderNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Devolve estoque físico das reservas já consumidas (cancelamento/reembolso
    /// antes do envio). <paramref name="isRefund"/> define o tipo de movimento
    /// (Refund vs Cancellation). Retorna a quantidade de itens reabastecidos.
    /// </summary>
    Task<int> RestockConsumedAsync(Guid orderId, string orderNumber, bool isRefund, CancellationToken cancellationToken);

    Task<int> ExpireReservationsAsync(int batchSize, CancellationToken cancellationToken);

    Task<int> GetAvailableStockAsync(Guid productId, CancellationToken cancellationToken);
}
