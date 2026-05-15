using Store.Domain.Common;

namespace Store.Domain.Products;

public sealed record ProductCreatedDomainEvent(Guid ProductId) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
