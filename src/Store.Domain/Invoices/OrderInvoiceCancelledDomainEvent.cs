using Store.Domain.Common;

namespace Store.Domain.Invoices;

/// <summary>Nota fiscal de um pedido foi cancelada. Alimenta timeline + e-mail.</summary>
public sealed record OrderInvoiceCancelledDomainEvent(Guid OrderId, string InvoiceNumber) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
