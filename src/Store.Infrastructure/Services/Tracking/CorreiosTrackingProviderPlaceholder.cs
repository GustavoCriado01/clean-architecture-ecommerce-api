using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.Tracking;

/// <summary>
/// Placeholder para integração futura com a API de rastreio dos Correios.
/// Não está registrado por padrão no DI — para ativar, registre-o como
/// <c>ITrackingProvider</c> em vez do <c>FakeTrackingProvider</c> quando o
/// contrato/credenciais estiverem disponíveis.
/// </summary>
internal sealed class CorreiosTrackingProviderPlaceholder : ITrackingProvider
{
    public Task<TrackingInfo?> GetAsync(string trackingCode, CancellationToken cancellationToken)
    {
        // Intencional: deixa a porta aberta sem depender de SDK pago.
        return Task.FromResult<TrackingInfo?>(null);
    }
}
