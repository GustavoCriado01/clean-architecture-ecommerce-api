using Store.Domain.Inventory;

namespace Store.Application.Inventory.Dtos;

/// <summary>Linha do livro-razão de estoque (somente leitura).</summary>
public sealed record InventoryMovementDto(
    Guid Id,
    DateTime CreatedAt,
    Guid ProductId,
    string ProductName,
    string ProductSku,
    int QuantityChange,
    MovementType MovementType,
    string? Reason,
    Guid? OrderId,
    string? OrderNumber,
    Guid? PerformedByUserId,
    string? PerformedByName,
    int PhysicalBefore,
    int PhysicalAfter,
    int ReservedBefore,
    int ReservedAfter,
    int AvailableBefore,
    int AvailableAfter,
    string? Notes);
