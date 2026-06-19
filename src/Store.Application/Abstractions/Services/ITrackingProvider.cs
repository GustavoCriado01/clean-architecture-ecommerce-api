namespace Store.Application.Abstractions.Services;

public sealed record TrackingEvent(
    string Status,
    string? Location,
    DateTime At,
    string? Notes);

public sealed record TrackingInfo(
    string Code,
    string CurrentStatus,
    IReadOnlyList<TrackingEvent> Events);

/// <summary>
/// Provedor de rastreio externo. Implementação <c>Fake</c> é a default em
/// dev/prod até existir contrato com transportadora real. O placeholder
/// <c>CorreiosTrackingProvider</c> deixa a porta aberta para integração.
/// </summary>
public interface ITrackingProvider
{
    Task<TrackingInfo?> GetAsync(string trackingCode, CancellationToken cancellationToken);
}
