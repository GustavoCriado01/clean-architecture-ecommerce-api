using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Inventory;

/// <summary>
/// Livro-razão IMUTÁVEL do estoque. Cada linha registra uma movimentação
/// (entrada, saída, reserva, liberação, expiração, consumo, cancelamento,
/// reembolso, ajuste manual) com snapshots de saldo físico/reservado/disponível
/// antes e depois, além de snapshots de produto e do autor da ação.
///
/// Não há mutações nem exclusão — apenas criação e leitura.
/// </summary>
public sealed class InventoryMovement : AggregateRoot
{
    public DateTime CreatedAt { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductNameSnapshot { get; private set; } = null!;
    public string ProductSkuSnapshot { get; private set; } = null!;

    public int QuantityChange { get; private set; }
    public MovementType MovementType { get; private set; }
    public string? Reason { get; private set; }

    public int PhysicalBefore { get; private set; }
    public int PhysicalAfter { get; private set; }
    public int ReservedBefore { get; private set; }
    public int ReservedAfter { get; private set; }
    public int AvailableBefore { get; private set; }
    public int AvailableAfter { get; private set; }

    public Guid? OrderId { get; private set; }
    public string? OrderNumber { get; private set; }
    public Guid? PaymentId { get; private set; }
    public Guid? InvoiceId { get; private set; }
    public Guid? ReservationId { get; private set; }

    public Guid? PerformedByUserId { get; private set; }
    public string? PerformedByNameSnapshot { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>
    /// Chave de deduplicação (ADR-040): impede duas movimentações equivalentes para o
    /// MESMO evento operacional (consume/refund/cancel/restock). Null para movimentos
    /// sem dedup (entrada inicial, ajuste manual, reserva/liberação/expiração). Único
    /// no banco quando não-nulo.
    /// </summary>
    public string? DedupKey { get; private set; }

    private InventoryMovement() { }

    public InventoryMovement(
        Guid productId,
        string productNameSnapshot,
        string productSkuSnapshot,
        int quantityChange,
        MovementType movementType,
        int physicalBefore,
        int physicalAfter,
        int reservedBefore,
        int reservedAfter,
        DateTime createdAt,
        string? reason = null,
        Guid? orderId = null,
        string? orderNumber = null,
        Guid? paymentId = null,
        Guid? invoiceId = null,
        Guid? reservationId = null,
        Guid? performedByUserId = null,
        string? performedByNameSnapshot = null,
        string? notes = null,
        string? dedupKey = null)
    {
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");

        ProductId = productId;
        ProductNameSnapshot = productNameSnapshot;
        ProductSkuSnapshot = productSkuSnapshot;
        QuantityChange = quantityChange;
        MovementType = movementType;
        PhysicalBefore = physicalBefore;
        PhysicalAfter = physicalAfter;
        ReservedBefore = reservedBefore;
        ReservedAfter = reservedAfter;
        AvailableBefore = physicalBefore - reservedBefore;
        AvailableAfter = physicalAfter - reservedAfter;
        CreatedAt = createdAt;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        OrderId = orderId;
        OrderNumber = orderNumber;
        PaymentId = paymentId;
        InvoiceId = invoiceId;
        ReservationId = reservationId;
        PerformedByUserId = performedByUserId;
        PerformedByNameSnapshot = performedByNameSnapshot;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        DedupKey = string.IsNullOrWhiteSpace(dedupKey) ? null : dedupKey.Trim();
    }
}
