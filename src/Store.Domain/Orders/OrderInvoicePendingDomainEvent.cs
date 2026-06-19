using Store.Domain.Common;

namespace Store.Domain.Orders;

/// <summary>Pedido entrou na etapa de emissão da nota fiscal.</summary>
public sealed record OrderInvoicePendingDomainEvent(Guid OrderId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
