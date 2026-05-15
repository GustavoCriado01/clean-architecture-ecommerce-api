using Store.Domain.Carts;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Carts;

public class CartTests
{
    [Fact]
    public void Constructor_EmptyCustomerId_Throws()
    {
        var act = () => new Cart(Guid.Empty);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void AddItem_SnapshotsNameAndEffectivePrice()
    {
        var product = SampleProduct(price: 100m);
        product.ApplyPromotionalPrice(new Money(80m));

        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(product, 2);

        cart.Items.Should().ContainSingle();
        var item = cart.Items.Single();
        item.UnitPrice.Should().Be(new Money(80m));
        item.Quantity.Should().Be(2);
        item.LineTotal.Should().Be(new Money(160m));
    }

    [Fact]
    public void AddItem_SameProductTwice_MergesQuantity()
    {
        var product = SampleProduct(stock: 10);
        var cart = new Cart(Guid.NewGuid());

        cart.AddItem(product, 2);
        cart.AddItem(product, 3);

        cart.Items.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public void AddItem_BeyondStock_ThrowsInsufficientStock()
    {
        var product = SampleProduct(stock: 3);
        var cart = new Cart(Guid.NewGuid());

        var act = () => cart.AddItem(product, 5);
        act.Should().Throw<InsufficientStockException>();
    }

    [Fact]
    public void AddItem_InactiveProduct_Throws()
    {
        var product = SampleProduct();
        product.Deactivate();
        var cart = new Cart(Guid.NewGuid());

        var act = () => cart.AddItem(product, 1);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void AddItem_NonPositiveQuantity_Throws()
    {
        var cart = new Cart(Guid.NewGuid());
        var act = () => cart.AddItem(SampleProduct(), 0);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ChangeItemQuantity_Recomputes()
    {
        var product = SampleProduct(price: 50m, stock: 10);
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(product, 2);

        cart.ChangeItemQuantity(product, 4);

        cart.Items.Single().Quantity.Should().Be(4);
        cart.Total.Should().Be(new Money(200m));
    }

    [Fact]
    public void ChangeItemQuantity_BeyondStock_Throws()
    {
        var product = SampleProduct(stock: 3);
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(product, 1);

        var act = () => cart.ChangeItemQuantity(product, 10);
        act.Should().Throw<InsufficientStockException>();
    }

    [Fact]
    public void RemoveItem_RecomputesTotal()
    {
        var p1 = SampleProduct(name: "Produto A", sku: "AAA-1", price: 10m);
        var p2 = SampleProduct(name: "Produto B", sku: "BBB-1", price: 20m);
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(p1, 1);
        cart.AddItem(p2, 1);

        cart.RemoveItem(p1.Id);

        cart.Items.Should().ContainSingle();
        cart.Total.Should().Be(new Money(20m));
    }

    [Fact]
    public void Clear_EmptiesItemsAndZerosTotal()
    {
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(SampleProduct(), 1);
        cart.Clear();
        cart.Items.Should().BeEmpty();
        cart.Total.Should().Be(Money.Zero());
    }

    [Fact]
    public void Total_SumsLineTotals()
    {
        var p1 = SampleProduct(name: "Produto A", sku: "AAA-1", price: 10m);
        var p2 = SampleProduct(name: "Produto B", sku: "BBB-1", price: 25m);
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(p1, 2);
        cart.AddItem(p2, 1);

        cart.Total.Should().Be(new Money(45m));
    }
}
