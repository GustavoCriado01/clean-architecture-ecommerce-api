using Store.Application.Common.Dtos;

namespace Store.Application.Orders.Dtos;

/// <summary>
/// Cotação de frete para o checkout. Quando <see cref="IsEstimated"/> é true, o
/// valor é um fallback estimado (provider indisponível) — a Store deve sinalizar
/// "frete estimado" e exibir <see cref="Message"/> (ADR-039).
/// </summary>
public sealed record ShippingQuoteDto(
    MoneyDto Cost,
    int? EstimatedDeliveryDays = null,
    bool IsEstimated = false,
    string? ServiceName = null,
    string? Message = null);
