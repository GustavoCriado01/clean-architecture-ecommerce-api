using Store.Domain.Common;

namespace Store.Domain.Orders;

/// <summary>Nota fiscal do pedido foi emitida (status InvoiceIssued).</summary>
public sealed record OrderInvoiceIssuedDomainEvent(Guid OrderId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
