using Store.Domain.Common;

namespace Store.Domain.Orders;

public sealed record OrderShippedDomainEvent(Guid OrderId, string? TrackingCode) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
