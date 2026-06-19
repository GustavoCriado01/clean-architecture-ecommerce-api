using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.Tracking;

/// <summary>
/// Fake provider — devolve um <see cref="TrackingInfo"/> com status genérico
/// se o código de rastreio existir. Não consulta nenhum sistema externo.
/// Substitua por uma implementação real (Correios, etc.) quando o contrato
/// estiver disponível.
/// </summary>
internal sealed class FakeTrackingProvider : ITrackingProvider
{
    private readonly IDateTimeProvider _clock;

    public FakeTrackingProvider(IDateTimeProvider clock)
    {
        _clock = clock;
    }

    public Task<TrackingInfo?> GetAsync(string trackingCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(trackingCode))
            return Task.FromResult<TrackingInfo?>(null);

        var info = new TrackingInfo(
            Code: trackingCode,
            CurrentStatus: "Em trânsito (simulado)",
            Events: new[]
            {
                new TrackingEvent(
                    Status: "Postado",
                    Location: "Centro de distribuição",
                    At: _clock.UtcNow.AddHours(-1),
                    Notes: "Objeto postado (simulação local)."),
            });
        return Task.FromResult<TrackingInfo?>(info);
    }
}
