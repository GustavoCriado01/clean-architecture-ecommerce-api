namespace Store.Domain.Orders;

/// <summary>
/// Origem do cálculo do frete registrado no pedido (ADR-039). Distingue uma cotação
/// real do provider de um valor estimado de fallback (provider lento/indisponível).
/// </summary>
public enum ShippingQuoteSource
{
    /// <summary>Cotação obtida do provider/serviço de frete configurado.</summary>
    ProviderQuote = 0,

    /// <summary>Valor estimado (fallback) usado porque o provider falhou/estourou timeout.</summary>
    Estimated = 1,
}
