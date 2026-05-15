using Store.Domain.Common;

namespace Store.Domain.Payments;

public sealed record PaymentApprovedDomainEvent(Guid PaymentId, Guid OrderId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
