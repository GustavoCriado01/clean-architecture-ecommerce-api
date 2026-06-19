using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;
using Store.Infrastructure.Services.Shipping;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Infrastructure.Resilience;

/// <summary>
/// Fallback de frete (ADR-039): provider lento/falho cai para valor estimado quando
/// habilitado; propaga erro quando desabilitado.
/// </summary>
public class ResilientShippingServiceTests
{
    private static readonly Address Destination =
        new("Rua A", "100", null, "Centro", "São Paulo", "SP", "01000-000", "Brasil");

    private static ResilientShippingService Build(
        IShippingService inner, ShippingFallbackOptions fallback,
        Store.Application.FeatureFlags.IFeatureFlagService? featureFlags = null)
    {
        var integration = Options.Create(new ExternalIntegrationsOptions
        {
            ShippingQuote = new ShippingQuoteResilienceOptions { Fallback = fallback },
        });
        var shipping = Options.Create(new ShippingOptions { Currency = "BRL" });

        // Por padrão, todas as flags ligadas (comportamento de resiliência original).
        if (featureFlags is null)
        {
            featureFlags = Substitute.For<Store.Application.FeatureFlags.IFeatureFlagService>();
            featureFlags.IsEnabledAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        }

        return new ResilientShippingService(
            inner,
            new PassthroughResilienceExecutor(),
            new StaticOptionsMonitor<ExternalIntegrationsOptions>(integration.Value),
            new StaticOptionsMonitor<ShippingOptions>(shipping.Value),
            featureFlags,
            NullLogger<ResilientShippingService>.Instance);
    }

    [Fact]
    public async Task ProviderFails_WithFallbackEnabled_ReturnsEstimated()
    {
        var inner = Substitute.For<IShippingService>();
        inner.CalculateAsync(Arg.Any<Address>(), Arg.Any<IReadOnlyCollection<ShippingItem>>(), Arg.Any<CancellationToken>())
            .Returns<Task<ShippingCalculation>>(_ => throw new TransientIntegrationException("provider fora do ar"));

        var fallback = new ShippingFallbackOptions
        {
            Enabled = true,
            EstimatedShippingCostInCents = 1990,
            EstimatedDeliveryDays = 7,
            ServiceName = "Frete estimado",
            Message = "Valor estimado.",
        };

        var result = await Build(inner, fallback)
            .CalculateAsync(Destination, Array.Empty<ShippingItem>(), CancellationToken.None);

        result.IsEstimated.Should().BeTrue();
        result.Source.Should().Be(ShippingQuoteSource.Estimated);
        result.Cost.Amount.Should().Be(19.90m);
        result.EstimatedDeliveryDays.Should().Be(7);
        result.ServiceName.Should().Be("Frete estimado");
    }

    [Fact]
    public async Task ProviderFails_WithFallbackDisabled_Propagates()
    {
        var inner = Substitute.For<IShippingService>();
        inner.CalculateAsync(Arg.Any<Address>(), Arg.Any<IReadOnlyCollection<ShippingItem>>(), Arg.Any<CancellationToken>())
            .Returns<Task<ShippingCalculation>>(_ => throw new TransientIntegrationException("provider fora do ar"));

        var act = () => Build(inner, new ShippingFallbackOptions { Enabled = false })
            .CalculateAsync(Destination, Array.Empty<ShippingItem>(), CancellationToken.None);

        await act.Should().ThrowAsync<TransientIntegrationException>();
    }

    [Fact]
    public async Task ProviderSucceeds_ReturnsProviderQuote()
    {
        var inner = Substitute.For<IShippingService>();
        inner.CalculateAsync(Arg.Any<Address>(), Arg.Any<IReadOnlyCollection<ShippingItem>>(), Arg.Any<CancellationToken>())
            .Returns(new ShippingCalculation(new Money(25m), 5));

        var result = await Build(inner, new ShippingFallbackOptions { Enabled = true })
            .CalculateAsync(Destination, Array.Empty<ShippingItem>(), CancellationToken.None);

        result.IsEstimated.Should().BeFalse();
        result.Source.Should().Be(ShippingQuoteSource.ProviderQuote);
        result.Cost.Amount.Should().Be(25m);
    }

    private sealed class StaticOptionsMonitor<T> : IOptionsMonitor<T>
    {
        public StaticOptionsMonitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
