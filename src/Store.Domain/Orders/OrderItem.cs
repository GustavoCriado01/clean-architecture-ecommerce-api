using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

/// <summary>
/// Item do pedido com SNAPSHOT histórico do produto e do preço (ADR-037). Não
/// depende do produto atual: se nome/SKU/imagem/preço mudarem (ou o produto for
/// removido), o item preserva os dados da compra.
/// </summary>
public sealed class OrderItem : Entity
{
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public string ProductSku { get; private set; } = null!;
    public string? ProductImageUrl { get; private set; }
    public Guid ProductCategoryId { get; private set; }
    public string? ProductCategoryName { get; private set; }

    /// <summary>Preço de tabela no momento da compra.</summary>
    public Money OriginalUnitPrice { get; private set; } = null!;
    /// <summary>Preço efetivamente cobrado por unidade (snapshot).</summary>
    public Money UnitPrice { get; private set; } = null!;
    public PriceSource PriceSource { get; private set; }
    public int Quantity { get; private set; }
    /// <summary>Total da linha (preço aplicado × quantidade), congelado na compra.</summary>
    public Money LineTotal { get; private set; } = null!;

    /// <summary>
    /// Preço promocional aplicado quando houve promoção (derivado do snapshot:
    /// é o próprio <see cref="UnitPrice"/> quando <see cref="PriceSource"/> é
    /// promocional, senão null). Computado para evitar owned-Money opcional dentro
    /// da coleção owned de itens (limitação do EF Core).
    /// </summary>
    public Money? PromotionalUnitPrice =>
        PriceSource == PriceSource.PromotionalPrice ? UnitPrice : null;

    private OrderItem() { }

    internal OrderItem(
        Guid productId,
        string productName,
        string productSku,
        string? productImageUrl,
        Guid productCategoryId,
        string? productCategoryName,
        Money originalUnitPrice,
        Money appliedUnitPrice,
        PriceSource priceSource,
        int quantity)
    {
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");
        if (string.IsNullOrWhiteSpace(productName)) throw new DomainException("Nome do produto é obrigatório.");
        if (appliedUnitPrice is null) throw new DomainException("Preço unitário é obrigatório.");
        if (originalUnitPrice is null) throw new DomainException("Preço original é obrigatório.");
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");

        ProductId = productId;
        ProductName = productName.Trim();
        ProductSku = string.IsNullOrWhiteSpace(productSku) ? "—" : productSku.Trim();
        ProductImageUrl = string.IsNullOrWhiteSpace(productImageUrl) ? null : productImageUrl.Trim();
        ProductCategoryId = productCategoryId;
        ProductCategoryName = string.IsNullOrWhiteSpace(productCategoryName) ? null : productCategoryName.Trim();
        OriginalUnitPrice = originalUnitPrice;
        UnitPrice = appliedUnitPrice;
        PriceSource = priceSource;
        Quantity = quantity;
        LineTotal = appliedUnitPrice.Multiply(quantity);
    }
}
