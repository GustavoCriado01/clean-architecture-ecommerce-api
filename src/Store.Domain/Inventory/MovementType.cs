namespace Store.Domain.Inventory;

/// <summary>Tipos de movimentação no livro-razão de estoque (auditoria).</summary>
public enum MovementType
{
    InitialStock = 1,
    ManualAdjustment = 2,
    Sale = 3,
    ReservationCreated = 4,
    ReservationReleased = 5,
    ReservationExpired = 6,
    ReservationConsumed = 7,
    Cancellation = 8,
    Refund = 9,
    Return = 10,
    InventoryCorrection = 11,
    ProductCreated = 12,
    ProductUpdated = 13
}
