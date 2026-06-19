using Store.Domain.Common;

namespace Store.Domain.Orders;

public sealed record OrderDeliveredDomainEvent(Guid OrderId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
