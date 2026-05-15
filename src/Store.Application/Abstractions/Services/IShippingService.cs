using Store.Domain.ValueObjects;

namespace Store.Application.Abstractions.Services;

public interface IShippingService
{
    Task<Money> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken);
}

public sealed record ShippingItem(Guid ProductId, int Quantity);
