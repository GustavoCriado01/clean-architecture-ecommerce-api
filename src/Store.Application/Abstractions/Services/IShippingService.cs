using Store.Domain.Orders;
using Store.Domain.ValueObjects;

namespace Store.Application.Abstractions.Services;

public interface IShippingService
{
    Task<ShippingCalculation> CalculateAsync(
        Address destination,
        IReadOnlyCollection<ShippingItem> items,
        CancellationToken cancellationToken);
}

public sealed record ShippingItem(Guid ProductId, int Quantity);

/// <summary>
/// Resultado do cálculo de frete: custo + prazo estimado (snapshot, ADR-037) +
/// origem do cálculo e mensagem (ADR-039 — provider real vs fallback estimado).
/// </summary>
public sealed record ShippingCalculation(
    Money Cost,
    int? EstimatedDeliveryDays,
    ShippingQuoteSource Source = ShippingQuoteSource.ProviderQuote,
    string? ServiceName = null,
    string? Message = null)
{
    public bool IsEstimated => Source == ShippingQuoteSource.Estimated;
}
