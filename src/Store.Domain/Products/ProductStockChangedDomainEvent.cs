using Store.Domain.Common;

namespace Store.Domain.Products;

public sealed record ProductStockChangedDomainEvent(
    Guid ProductId,
    int OldStock,
    int NewStock) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
