namespace Store.Application.Abstractions.Services;

/// <summary>
/// Provider logístico que CRIA e CANCELA fretes no parceiro externo (ADR-035).
/// Distinto de <see cref="IShippingService"/>, que apenas calcula o CUSTO do frete.
/// A criação pode falhar (provider fora do ar / recusa) — o resultado é modelado
/// como dado, não exceção, para que a camada de resiliência decida o desfecho.
/// </summary>
public interface IShippingProvider
{
    Task<ShipmentCreationResult> CreateShipmentAsync(
        Guid orderId,
        string? idempotencyKey,
        CancellationToken cancellationToken);

    Task<ShipmentCancelResult> CancelShipmentAsync(
        Guid orderId,
        string externalShipmentId,
        CancellationToken cancellationToken);
}

public sealed record ShipmentCreationResult(
    bool Success,
    string? ExternalShipmentId,
    string? TrackingCode,
    string? Error);

public sealed record ShipmentCancelResult(bool Success, string? Error);
