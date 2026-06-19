using Store.Domain.Common;

namespace Store.Domain.Orders;

/// <summary>
/// Registro imutável de uma transição de status de pedido. Cada mudança em
/// <see cref="Order.Status"/> gera um <see cref="OrderStatusHistoryEntry"/>
/// que serve tanto para a tela de rastreio do cliente quanto para a auditoria
/// do admin.
/// </summary>
public sealed class OrderStatusHistoryEntry : Entity
{
    public Guid OrderId { get; private set; }
    public OrderStatus? PreviousStatus { get; private set; }
    public OrderStatus NewStatus { get; private set; }
    public Guid? ChangedByUserId { get; private set; }
    public string? ChangedByRole { get; private set; }
    public string? Reason { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private OrderStatusHistoryEntry() { }

    public OrderStatusHistoryEntry(
        Guid orderId,
        OrderStatus? previousStatus,
        OrderStatus newStatus,
        Guid? changedByUserId,
        string? changedByRole,
        string? reason,
        DateTime createdAt)
    {
        OrderId = orderId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        ChangedByUserId = changedByUserId;
        ChangedByRole = changedByRole;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        CreatedAt = createdAt;
    }
}
