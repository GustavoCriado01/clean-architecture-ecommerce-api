using Store.Domain.Common;
using Store.Domain.ValueObjects;

namespace Store.Domain.Carts;

public sealed class CartItem : Entity
{
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public Money UnitPrice { get; private set; } = null!;
    public int Quantity { get; private set; }

    public Money LineTotal => UnitPrice.Multiply(Quantity);

    private CartItem() { }

    internal CartItem(Guid productId, string productName, Money unitPrice, int quantity)
    {
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    internal void IncreaseQuantity(int quantity) => Quantity += quantity;

    internal void ChangeQuantity(int quantity) => Quantity = quantity;
}
