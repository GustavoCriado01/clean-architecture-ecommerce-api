namespace Store.Domain.Orders;

/// <summary>
/// Origem do preço aplicado a um <see cref="OrderItem"/> no momento da compra
/// (snapshot histórico, ADR-037). Permite explicar, anos depois, por que o item
/// foi vendido por aquele valor.
/// </summary>
public enum PriceSource
{
    /// <summary>Preço de tabela do produto.</summary>
    RegularPrice = 1,
    /// <summary>Preço promocional vigente no momento da compra.</summary>
    PromotionalPrice = 2
}
