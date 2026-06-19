using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping;

/// <summary>
/// Provider logístico fake (ADR-035): cria/cancela "fretes" sem parceiro real.
/// Configurável (<see cref="ShippingProviderOptions"/>) para simular falhas e
/// exercitar a resiliência. Em produção, troca-se por Correios/Melhor Envio/etc.
/// sem mexer no domínio.
/// </summary>
internal sealed class FakeShippingProvider : IShippingProvider
{
    private readonly IOptionsMonitor<ShippingProviderOptions> _options;

    public FakeShippingProvider(IOptionsMonitor<ShippingProviderOptions> options)
    {
        _options = options;
    }

    public Task<ShipmentCreationResult> CreateShipmentAsync(
        Guid orderId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        // ADR-039: transitório é exceção (a pipeline re-tenta com backoff); recusa
        // definitiva volta como dado (Success=false).
        if (_options.CurrentValue.Mode == FakeShippingMode.CreationTransient)
            throw new Store.Application.Common.TransientIntegrationException(
                "Provider logístico indisponível (fake transient).");

        var fails = _options.CurrentValue.Mode switch
        {
            FakeShippingMode.CreationFails => true,
            FakeShippingMode.Random => Random.Shared.Next(0, 2) == 0,
            _ => false,
        };

        if (fails)
            return Task.FromResult(new ShipmentCreationResult(false, null, null, "Provider logístico indisponível (fake)."));

        var externalId = $"SHIP-{Guid.NewGuid():N}";
        var tracking = $"BR{Random.Shared.Next(100000000, 999999999)}FK";
        return Task.FromResult(new ShipmentCreationResult(true, externalId, tracking, null));
    }

    public Task<ShipmentCancelResult> CancelShipmentAsync(
        Guid orderId, string externalShipmentId, CancellationToken cancellationToken)
    {
        var fails = _options.CurrentValue.Mode switch
        {
            FakeShippingMode.CancelFails => true,
            FakeShippingMode.Random => Random.Shared.Next(0, 2) == 0,
            _ => false,
        };

        return Task.FromResult(fails
            ? new ShipmentCancelResult(false, "Não foi possível cancelar o frete no provider (fake).")
            : new ShipmentCancelResult(true, null));
    }
}
