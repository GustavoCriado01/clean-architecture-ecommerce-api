using Store.Domain.Common;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

public sealed record OrderCreatedDomainEvent(
    Guid OrderId,
    Guid CustomerId,
    Money Total) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
