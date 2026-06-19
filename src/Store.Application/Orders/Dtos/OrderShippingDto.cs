using Store.Application.Common.Dtos;

namespace Store.Application.Orders.Dtos;

/// <summary>Snapshot do frete contratado no pedido (histórico).</summary>
public sealed record OrderShippingDto(
    MoneyDto Cost,
    int? EstimatedDeliveryDays,
    string? DestinationZipCode,
    string? ServiceName,
    // ADR-039: frete estimado (fallback) vs cotação real do provider.
    bool IsEstimated = false,
    string? Message = null);
