using Store.Domain.Common;

namespace Store.Domain.Orders;

public sealed record OrderRequiresManualReviewDomainEvent(Guid OrderId, string? Reason) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
