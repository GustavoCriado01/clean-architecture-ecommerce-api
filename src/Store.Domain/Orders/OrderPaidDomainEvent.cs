using Store.Domain.Common;

namespace Store.Domain.Orders;

public sealed record OrderPaidDomainEvent(Guid OrderId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
