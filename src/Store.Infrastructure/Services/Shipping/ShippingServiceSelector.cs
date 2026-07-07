using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Services;
using Store.Application.FeatureFlags;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;

namespace Store.Infrastructure.Services.Shipping;

/// <summary>
/// Escolhe o provider de cotação em tempo de execução (ADR-054): com a flag
/// <see cref="FeatureFlagKeys.Shipping.MelhorEnvioEnabled"/> LIGADA usa o Melhor Envio;
/// DESLIGADA degrada para o cálculo interno (<see cref="ConfigurableShippingService"/>),
/// mantendo o checkout funcional. É o "inner" do <c>ResilientShippingService</c>.
/// </summary>
internal sealed class ShippingServiceSelector : IShippingService
{
    private readonly IFeatureFlagService _featureFlags;
    private readonly MelhorEnvioShippingService _melhorEnvio;
    private readonly ConfigurableShippingService _internal;
    private readonly ILogger<ShippingServiceSelector> _logger;

    public ShippingServiceSelector(
        IFeatureFlagService featureFlags,
        MelhorEnvioShippingService melhorEnvio,
        ConfigurableShippingService @internal,
        ILogger<ShippingServiceSelector> logger)
    {
        _featureFlags = featureFlags;
        _melhorEnvio = melhorEnvio;
        _internal = @internal;
        _logger = logger;
    }

    public async Task<ShippingCalculation> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken)
    {
        var useMelhorEnvio = await _featureFlags.IsEnabledAsync(
            FeatureFlagKeys.Shipping.MelhorEnvioEnabled, cancellationToken);

        if (useMelhorEnvio)
            return await _melhorEnvio.CalculateAsync(destination, items, cancellationToken);

        _logger.LogDebug("Flag Melhor Envio desligada — usando cálculo de frete interno.");
        return await _internal.CalculateAsync(destination, items, cancellationToken);
    }
}
