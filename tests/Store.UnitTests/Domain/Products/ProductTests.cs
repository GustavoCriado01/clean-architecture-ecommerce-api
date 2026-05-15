using Store.Domain.Exceptions;
using Store.Domain.Products;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Products;

public class ProductTests
{
    [Fact]
    public void Constructor_Valid_RaisesProductCreatedDomainEvent()
    {
        var categoryId = Guid.NewGuid();
        var product = new Product("Teclado", "Mecânico", new Sku("KB-1"),
            new Money(250m), 5, categoryId);

        product.IsActive.Should().BeTrue();
        product.Stock.Should().Be(5);
        product.CategoryId.Should().Be(categoryId);
        product.DomainEvents.Should().ContainSingle(e => e is ProductCreatedDomainEvent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    public void Constructor_InvalidName_Throws(string name)
    {
        var act = () => new Product(name, "x", new Sku("KB-1"), new Money(10m), 1, Guid.NewGuid());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_NegativePrice_Throws()
    {
        var act = () => new Product("Teclado", "x", new Sku("KB-1"),
            new Money(-1m), 1, Guid.NewGuid());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_NegativeStock_Throws()
    {
        var act = () => new Product("Teclado", "x", new Sku("KB-1"),
            new Money(10m), -1, Guid.NewGuid());
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_EmptyCategoryId_Throws()
    {
        var act = () => new Product("Teclado", "x", new Sku("KB-1"),
            new Money(10m), 1, Guid.Empty);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ApplyPromotionalPrice_HigherThanPrice_Throws()
    {
        var product = SampleProduct(price: 100m);
        var act = () => product.ApplyPromotionalPrice(new Money(150m));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ApplyPromotionalPrice_LowerThanPrice_Sets()
    {
        var product = SampleProduct(price: 100m);
        product.ApplyPromotionalPrice(new Money(80m));
        product.PromotionalPrice.Should().Be(new Money(80m));
        product.EffectivePrice.Should().Be(new Money(80m));
    }

    [Fact]
    public void ChangePrice_Lower_RemovesNowInvalidPromotionalPrice()
    {
        var product = SampleProduct(price: 100m);
        product.ApplyPromotionalPrice(new Money(80m));
        product.ChangePrice(new Money(50m));
        product.PromotionalPrice.Should().BeNull();
        product.EffectivePrice.Should().Be(new Money(50m));
    }

    [Fact]
    public void IncreaseStock_Positive_RaisesEvent()
    {
        var product = SampleProduct(stock: 5);
        product.IncreaseStock(3);
        product.Stock.Should().Be(8);
        product.DomainEvents.Should().ContainSingle(e => e is ProductStockChangedDomainEvent);
    }

    [Fact]
    public void DecreaseStock_AboveAvailable_ThrowsInsufficientStock()
    {
        var product = SampleProduct(stock: 2);
        var act = () => product.DecreaseStock(5);
        act.Should().Throw<InsufficientStockException>();
    }

    [Fact]
    public void DecreaseStock_Valid_RaisesEvent()
    {
        var product = SampleProduct(stock: 5);
        product.DecreaseStock(2);
        product.Stock.Should().Be(3);
        product.DomainEvents.Should().ContainSingle(e => e is ProductStockChangedDomainEvent);
    }

    [Fact]
    public void IncreaseStock_NonPositive_Throws()
    {
        var product = SampleProduct();
        var act = () => product.IncreaseStock(0);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Activate_Deactivate_TogglesFlag()
    {
        var product = SampleProduct();
        product.Deactivate();
        product.IsActive.Should().BeFalse();
        product.Activate();
        product.IsActive.Should().BeTrue();
    }

    [Fact]
    public void EnsureCanBeSold_Inactive_Throws()
    {
        var product = SampleProduct(stock: 10);
        product.Deactivate();
        var act = () => product.EnsureCanBeSold(1);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnsureCanBeSold_NotEnoughStock_ThrowsInsufficientStock()
    {
        var product = SampleProduct(stock: 1);
        var act = () => product.EnsureCanBeSold(5);
        act.Should().Throw<InsufficientStockException>();
    }

    [Fact]
    public void EnsureCanBeSold_OkConditions_DoesNotThrow()
    {
        var product = SampleProduct(stock: 10);
        var act = () => product.EnsureCanBeSold(3);
        act.Should().NotThrow();
    }
}
