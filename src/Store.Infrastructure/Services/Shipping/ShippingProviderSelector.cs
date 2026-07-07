using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Services;
using Store.Application.FeatureFlags;
using Store.Infrastructure.Services.Shipping.MelhorEnvio;

namespace Store.Infrastructure.Services.Shipping;

/// <summary>
/// Escolhe o provider logístico em runtime (ADR-054): flag
/// <see cref="FeatureFlagKeys.Shipping.MelhorEnvioEnabled"/> LIGADA usa o Melhor Envio;
/// DESLIGADA usa o provider interno (<see cref="FakeShippingProvider"/>).
///
/// <para>
/// Limitação v1: o cancelamento também segue a flag atual. Se a flag for desligada
/// entre criar (no Melhor Envio) e cancelar, o cancelamento iria para o provider
/// interno. Roteamento por origem do envio fica como melhoria futura.
/// </para>
/// </summary>
internal sealed class ShippingProviderSelector : IShippingProvider
{
    private readonly IFeatureFlagService _featureFlags;
    private readonly MelhorEnvioShippingProvider _melhorEnvio;
    private readonly FakeShippingProvider _internal;
    private readonly ILogger<ShippingProviderSelector> _logger;

    public ShippingProviderSelector(
        IFeatureFlagService featureFlags,
        MelhorEnvioShippingProvider melhorEnvio,
        FakeShippingProvider @internal,
        ILogger<ShippingProviderSelector> logger)
    {
        _featureFlags = featureFlags;
        _melhorEnvio = melhorEnvio;
        _internal = @internal;
        _logger = logger;
    }

    public async Task<ShipmentCreationResult> CreateShipmentAsync(
        Guid orderId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var provider = await ResolveAsync(cancellationToken);
        return await provider.CreateShipmentAsync(orderId, idempotencyKey, cancellationToken);
    }

    public async Task<ShipmentCancelResult> CancelShipmentAsync(
        Guid orderId, string externalShipmentId, CancellationToken cancellationToken)
    {
        var provider = await ResolveAsync(cancellationToken);
        return await provider.CancelShipmentAsync(orderId, externalShipmentId, cancellationToken);
    }

    private async Task<IShippingProvider> ResolveAsync(CancellationToken cancellationToken)
    {
        if (await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Shipping.MelhorEnvioEnabled, cancellationToken))
            return _melhorEnvio;

        _logger.LogDebug("Flag Melhor Envio desligada — usando provider de envio interno.");
        return _internal;
    }
}
