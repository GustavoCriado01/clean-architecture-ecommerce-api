using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Domain.Carts;

public sealed class Cart : AggregateRoot
{
    private readonly List<CartItem> _items = new();

    public Guid CustomerId { get; private set; }
    public IReadOnlyCollection<CartItem> Items => _items.AsReadOnly();

    public Money Total =>
        _items.Count == 0
            ? Money.Zero()
            : _items.Aggregate(Money.Zero(_items[0].UnitPrice.Currency),
                (acc, item) => acc.Add(item.LineTotal));

    private Cart() { }

    public Cart(Guid customerId)
    {
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        CustomerId = customerId;
    }

    public void AddItem(Product product, int quantity)
    {
        if (product is null) throw new DomainException("Produto é obrigatório.");
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");

        var existing = _items.FirstOrDefault(i => i.ProductId == product.Id);
        var totalRequested = (existing?.Quantity ?? 0) + quantity;
        product.EnsureCanBeSold(totalRequested);

        if (existing is not null)
            existing.IncreaseQuantity(quantity);
        else
            _items.Add(new CartItem(product.Id, product.Name, product.EffectivePrice, quantity));
    }

    public void ChangeItemQuantity(Product product, int quantity)
    {
        if (product is null) throw new DomainException("Produto é obrigatório.");
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");

        var item = _items.FirstOrDefault(i => i.ProductId == product.Id)
            ?? throw new DomainException("Item não encontrado no carrinho.");

        product.EnsureCanBeSold(quantity);
        item.ChangeQuantity(quantity);
    }

    public void RemoveItem(Guid productId)
    {
        var item = _items.FirstOrDefault(i => i.ProductId == productId)
            ?? throw new DomainException("Item não encontrado no carrinho.");
        _items.Remove(item);
    }

    public void Clear() => _items.Clear();
}
