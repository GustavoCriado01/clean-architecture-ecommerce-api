using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Inventory;
using Store.Domain.Products;

namespace Store.Application.Inventory;

internal sealed class InventoryMovementService : IInventoryMovementService
{
    private readonly IInventoryMovementRepository _movements;
    private readonly IInventoryReservationRepository _reservations;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;

    public InventoryMovementService(
        IInventoryMovementRepository movements,
        IInventoryReservationRepository reservations,
        ICurrentUserService currentUser,
        IDateTimeProvider clock)
    {
        _movements = movements;
        _reservations = reservations;
        _currentUser = currentUser;
        _clock = clock;
    }

    public Task RecordInitialStockAsync(Product product, CancellationToken ct)
    {
        Add(product, product.Stock, MovementType.InitialStock,
            physicalBefore: 0, physicalAfter: product.Stock, reservedBefore: 0, reservedAfter: 0);
        return Task.CompletedTask;
    }

    public async Task RecordManualAdjustmentAsync(
        Product product, int physicalBefore, int physicalAfter, string reason, CancellationToken ct)
    {
        var reserved = await _reservations.GetActiveReservedQuantityAsync(product.Id, ct);
        Add(product, physicalAfter - physicalBefore, MovementType.ManualAdjustment,
            physicalBefore, physicalAfter, reserved, reserved, reason: reason);
    }

    public Task RecordReservationCreatedAsync(
        Product product, InventoryReservation reservation, int reservedBefore, string? orderNumber, CancellationToken ct)
    {
        // Reserva não mexe no físico; reduz o disponível.
        Add(product, -reservation.Quantity, MovementType.ReservationCreated,
            physicalBefore: product.Stock, physicalAfter: product.Stock,
            reservedBefore: reservedBefore, reservedAfter: reservedBefore + reservation.Quantity,
            orderId: reservation.OrderId, orderNumber: orderNumber, reservationId: reservation.Id);
        return Task.CompletedTask;
    }

    public Task RecordReservationReleasedAsync(
        Product product, InventoryReservation reservation, int reservedBefore, string? orderNumber, CancellationToken ct)
    {
        Add(product, reservation.Quantity, MovementType.ReservationReleased,
            physicalBefore: product.Stock, physicalAfter: product.Stock,
            reservedBefore: reservedBefore, reservedAfter: reservedBefore - reservation.Quantity,
            orderId: reservation.OrderId, orderNumber: orderNumber, reservationId: reservation.Id);
        return Task.CompletedTask;
    }

    public Task RecordReservationExpiredAsync(
        Product product, InventoryReservation reservation, int reservedBefore, CancellationToken ct)
    {
        Add(product, reservation.Quantity, MovementType.ReservationExpired,
            physicalBefore: product.Stock, physicalAfter: product.Stock,
            reservedBefore: reservedBefore, reservedAfter: reservedBefore - reservation.Quantity,
            orderId: reservation.OrderId, reservationId: reservation.Id,
            reason: "Reserva expirada");
        return Task.CompletedTask;
    }

    public Task RecordReservationConsumedAsync(
        Product product, InventoryReservation reservation, int physicalBefore, int reservedBefore,
        string? orderNumber, CancellationToken ct)
    {
        // Consumo: reduz o físico e tira a reserva de "ativa". DedupKey impede baixa
        // dupla do mesmo (pedido, produto) — ADR-040.
        Add(product, -reservation.Quantity, MovementType.ReservationConsumed,
            physicalBefore, physicalBefore - reservation.Quantity,
            reservedBefore, reservedBefore - reservation.Quantity,
            orderId: reservation.OrderId, orderNumber: orderNumber, reservationId: reservation.Id,
            dedupKey: $"consume:{reservation.OrderId:N}:{product.Id:N}");
        return Task.CompletedTask;
    }

    public async Task RecordCancellationAsync(
        Product product, int quantity, int physicalBefore, Guid orderId, string orderNumber, CancellationToken ct)
    {
        var reserved = await _reservations.GetActiveReservedQuantityAsync(product.Id, ct);
        Add(product, quantity, MovementType.Cancellation,
            physicalBefore, physicalBefore + quantity, reserved, reserved,
            orderId: orderId, orderNumber: orderNumber, reason: $"Cancelamento do pedido {orderNumber}",
            dedupKey: $"cancel:{orderId:N}:{product.Id:N}");
    }

    public async Task RecordRefundAsync(
        Product product, int quantity, int physicalBefore, Guid orderId, string orderNumber, CancellationToken ct)
    {
        var reserved = await _reservations.GetActiveReservedQuantityAsync(product.Id, ct);
        Add(product, quantity, MovementType.Refund,
            physicalBefore, physicalBefore + quantity, reserved, reserved,
            orderId: orderId, orderNumber: orderNumber, reason: $"Reembolso do pedido {orderNumber}",
            dedupKey: $"refund:{orderId:N}:{product.Id:N}");
    }

    private void Add(
        Product product,
        int quantityChange,
        MovementType type,
        int physicalBefore,
        int physicalAfter,
        int reservedBefore,
        int reservedAfter,
        string? reason = null,
        Guid? orderId = null,
        string? orderNumber = null,
        Guid? reservationId = null,
        string? dedupKey = null)
    {
        _movements.Add(new InventoryMovement(
            productId: product.Id,
            productNameSnapshot: product.Name,
            productSkuSnapshot: product.Sku.Value,
            quantityChange: quantityChange,
            movementType: type,
            physicalBefore: physicalBefore,
            physicalAfter: physicalAfter,
            reservedBefore: reservedBefore,
            reservedAfter: reservedAfter,
            createdAt: _clock.UtcNow,
            reason: reason,
            orderId: orderId,
            orderNumber: orderNumber,
            reservationId: reservationId,
            performedByUserId: _currentUser.UserId,
            performedByNameSnapshot: _currentUser.UserEmail ?? "Sistema",
            dedupKey: dedupKey));
    }
}
