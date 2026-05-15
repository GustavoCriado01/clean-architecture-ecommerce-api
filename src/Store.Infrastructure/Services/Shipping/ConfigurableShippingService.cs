using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping;

internal sealed class ConfigurableShippingService : IShippingService
{
    private readonly IOptionsMonitor<ShippingOptions> _options;

    public ConfigurableShippingService(IOptionsMonitor<ShippingOptions> options)
    {
        _options = options;
    }

    public Task<Money> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken)
    {
        var settings = _options.CurrentValue;
        var totalQuantity = items.Sum(i => i.Quantity);

        if (settings.FreeAboveQuantity > 0 && totalQuantity >= settings.FreeAboveQuantity)
            return Task.FromResult(Money.Zero(settings.Currency));

        var amount = settings.BaseCost + (settings.PerItemCost * totalQuantity);
        return Task.FromResult(new Money(amount, settings.Currency));
    }
}
