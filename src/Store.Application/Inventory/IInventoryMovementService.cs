using Store.Domain.Inventory;
using Store.Domain.Products;

namespace Store.Application.Inventory;

/// <summary>
/// Ponto ÚNICO de criação de <see cref="InventoryMovement"/> (livro-razão).
/// Os métodos apenas encenam a movimentação (o caller chama SaveChanges).
/// Convenção de saldos: Physical = estoque físico; Reserved = reservas ativas;
/// Available = Physical − Reserved.
/// </summary>
public interface IInventoryMovementService
{
    Task RecordInitialStockAsync(Product product, CancellationToken cancellationToken);

    Task RecordManualAdjustmentAsync(
        Product product, int physicalBefore, int physicalAfter, string reason, CancellationToken cancellationToken);

    Task RecordReservationCreatedAsync(
        Product product, InventoryReservation reservation, int reservedBefore,
        string? orderNumber, CancellationToken cancellationToken);

    Task RecordReservationReleasedAsync(
        Product product, InventoryReservation reservation, int reservedBefore,
        string? orderNumber, CancellationToken cancellationToken);

    Task RecordReservationExpiredAsync(
        Product product, InventoryReservation reservation, int reservedBefore,
        CancellationToken cancellationToken);

    Task RecordReservationConsumedAsync(
        Product product, InventoryReservation reservation, int physicalBefore, int reservedBefore,
        string? orderNumber, CancellationToken cancellationToken);

    Task RecordCancellationAsync(
        Product product, int quantity, int physicalBefore,
        Guid orderId, string orderNumber, CancellationToken cancellationToken);

    Task RecordRefundAsync(
        Product product, int quantity, int physicalBefore,
        Guid orderId, string orderNumber, CancellationToken cancellationToken);
}
