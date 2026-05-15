using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Products;

public sealed class Product : AggregateRoot
{
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public Sku Sku { get; private set; } = null!;
    public Money Price { get; private set; } = null!;
    public Money? PromotionalPrice { get; private set; }
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }
    public Guid CategoryId { get; private set; }

    public Money EffectivePrice => PromotionalPrice ?? Price;

    private Product() { }

    public Product(string name, string description, Sku sku, Money price, int stock, Guid categoryId)
    {
        if (sku is null) throw new DomainException("SKU é obrigatório.");
        if (price is null) throw new DomainException("Preço é obrigatório.");
        if (price.IsNegative) throw new DomainException("Preço não pode ser negativo.");
        if (stock < 0) throw new DomainException("Estoque não pode ser negativo.");
        if (categoryId == Guid.Empty) throw new DomainException("Categoria é obrigatória.");

        SetName(name);
        SetDescription(description);
        Sku = sku;
        Price = price;
        Stock = stock;
        CategoryId = categoryId;
        IsActive = true;

        Raise(new ProductCreatedDomainEvent(Id));
    }

    public void Rename(string name) => SetName(name);

    public void UpdateDescription(string description) => SetDescription(description);

    public void ChangePrice(Money newPrice)
    {
        if (newPrice is null) throw new DomainException("Preço é obrigatório.");
        if (newPrice.IsNegative) throw new DomainException("Preço não pode ser negativo.");

        Price = newPrice;

        if (PromotionalPrice is not null && PromotionalPrice > newPrice)
            PromotionalPrice = null;
    }

    public void ApplyPromotionalPrice(Money promotionalPrice)
    {
        if (promotionalPrice is null) throw new DomainException("Preço promocional é obrigatório.");
        if (promotionalPrice.IsNegative) throw new DomainException("Preço promocional não pode ser negativo.");
        if (promotionalPrice > Price) throw new DomainException("Preço promocional não pode ser maior que o preço.");

        PromotionalPrice = promotionalPrice;
    }

    public void RemovePromotionalPrice() => PromotionalPrice = null;

    public void IncreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");

        var oldStock = Stock;
        Stock += quantity;
        Raise(new ProductStockChangedDomainEvent(Id, oldStock, Stock));
    }

    public void DecreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");
        if (quantity > Stock)
            throw new InsufficientStockException(
                $"Estoque insuficiente para o produto '{Name}' (disponível: {Stock}, solicitado: {quantity}).");

        var oldStock = Stock;
        Stock -= quantity;
        Raise(new ProductStockChangedDomainEvent(Id, oldStock, Stock));
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    public void AssignToCategory(Guid categoryId)
    {
        if (categoryId == Guid.Empty) throw new DomainException("Categoria é obrigatória.");
        CategoryId = categoryId;
    }

    public void EnsureCanBeSold(int quantity)
    {
        if (!IsActive)
            throw new DomainException($"Produto '{Name}' está inativo e não pode ser vendido.");
        if (quantity <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");
        if (Stock < quantity)
            throw new InsufficientStockException(
                $"Estoque insuficiente para o produto '{Name}' (disponível: {Stock}, solicitado: {quantity}).");
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome é obrigatório.");
        var trimmed = name.Trim();
        if (trimmed.Length is < 3 or > 200)
            throw new DomainException("Nome deve ter entre 3 e 200 caracteres.");
        Name = trimmed;
    }

    private void SetDescription(string description)
    {
        var value = description?.Trim() ?? string.Empty;
        if (value.Length > 2000)
            throw new DomainException("Descrição excede 2000 caracteres.");
        Description = value;
    }
}
