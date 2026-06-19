using Store.Domain.Categories;
using Store.Domain.Coupons;
using Store.Domain.Customers;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain;

internal static class TestFactories
{
    public static Address SampleAddress() =>
        new("Rua A", "100", null, "Centro", "São Paulo", "SP", "01000-000", "Brasil");

    public static Category SampleCategory(string name = "Eletrônicos", string slug = "eletronicos")
        => new(name, slug);

    public static Customer SampleCustomer(
        string name = "Ana Silva",
        string email = "ana@example.com",
        string phone = "11999999999")
        => new(name, new Email(email), phone);

    public static Product SampleProduct(
        string name = "Mouse Gamer",
        string sku = "MOUSE-001",
        decimal price = 100m,
        int stock = 10,
        Guid? categoryId = null)
    {
        var product = new Product(
            name,
            "Descrição do produto",
            new Sku(sku),
            new Money(price),
            stock,
            categoryId ?? Guid.NewGuid());
        product.ClearDomainEvents();
        return product;
    }

    public static Coupon PercentageCoupon(string code = "PROMO10", decimal percent = 10m,
        Money? minOrder = null, DateTime? expiresAt = null, int? maxUses = null)
        => new(code, CouponType.Percentage, percent, minOrder, expiresAt, maxUses);

    public static Coupon FixedCoupon(string code = "FLAT20", decimal amount = 20m,
        Money? minOrder = null, DateTime? expiresAt = null, int? maxUses = null)
        => new(code, CouponType.FixedAmount, amount, minOrder, expiresAt, maxUses);
}
