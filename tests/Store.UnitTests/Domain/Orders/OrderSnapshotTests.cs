using Store.Domain.Customers;
using Store.Domain.Orders;
using Store.Domain.Products;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Domain.Orders;

/// <summary>
/// Snapshots históricos do pedido (ADR-037): o pedido congela produto/preço/cliente/
/// endereço/cupom/frete da compra e não depende do estado atual das entidades.
/// </summary>
public class OrderSnapshotTests
{
    private static readonly DateTime Now = new(2026, 6, 10, 12, 0, 0, DateTimeKind.Utc);

    private static (Order order, Product product, Customer customer) CreateOrder(bool withPromo = false, bool withImage = false)
    {
        var categoryId = Guid.NewGuid();
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        customer.SetFiscalProfile("12345678900", CustomerType.Individual);

        var product = TestFactories.SampleProduct(name: "Mouse Gamer", sku: "MOUSE-001", price: 100m, categoryId: categoryId);
        if (withPromo) product.ApplyPromotionalPrice(new Money(80m));
        if (withImage)
            product.AddImage(Guid.NewGuid(), "key", "https://cdn/x.webp", "https://cdn/x-thumb.webp", "alt", "image/webp", 1234, Now);

        var categoryNames = new Dictionary<Guid, string> { [categoryId] = "Eletrônicos" };

        var order = Order.Create(
            "ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 2) }, new Money(15m), coupon: null, now: Now,
            categoryNames: categoryNames, shippingEstimatedDays: 7);

        return (order, product, customer);
    }

    [Fact]
    public void Create_SnapshotsProductData()
    {
        var (order, _, _) = CreateOrder(withImage: true);
        var item = order.Items.Single();

        item.ProductName.Should().Be("Mouse Gamer");
        item.ProductSku.Should().Be("MOUSE-001");
        item.ProductImageUrl.Should().Be("https://cdn/x.webp");
        item.ProductCategoryName.Should().Be("Eletrônicos");
    }

    [Fact]
    public void Create_SnapshotsAppliedAndOriginalPrice_RegularSource()
    {
        var (order, _, _) = CreateOrder();
        var item = order.Items.Single();

        item.UnitPrice.Amount.Should().Be(100m);
        item.OriginalUnitPrice.Amount.Should().Be(100m);
        item.PriceSource.Should().Be(PriceSource.RegularPrice);
        item.PromotionalUnitPrice.Should().BeNull();
        item.LineTotal.Amount.Should().Be(200m);
    }

    [Fact]
    public void Create_WithPromo_SnapshotsPromotionalPriceAndSource()
    {
        var (order, _, _) = CreateOrder(withPromo: true);
        var item = order.Items.Single();

        item.OriginalUnitPrice.Amount.Should().Be(100m);
        item.UnitPrice.Amount.Should().Be(80m);
        item.PriceSource.Should().Be(PriceSource.PromotionalPrice);
        item.PromotionalUnitPrice!.Amount.Should().Be(80m);
        item.LineTotal.Amount.Should().Be(160m);
    }

    [Fact]
    public void Create_SnapshotsCustomerAndRecipient()
    {
        var (order, _, customer) = CreateOrder();

        order.CustomerSnapshot.Name.Should().Be(customer.Name);
        order.CustomerSnapshot.Email.Should().Be(customer.Email.Value);
        order.CustomerSnapshot.Phone.Should().Be(customer.Phone);
        order.CustomerSnapshot.Document.Should().Be("12345678900");
        order.CustomerSnapshot.Type.Should().Be(CustomerType.Individual);
        order.ShippingAddress.RecipientName.Should().Be(customer.Name);
        order.ShippingAddress.RecipientPhone.Should().Be(customer.Phone);
        order.ShippingAddress.Street.Should().Be("Rua A");
    }

    [Fact]
    public void Create_SnapshotsShipping()
    {
        var (order, _, _) = CreateOrder();
        order.ShippingSnapshot.Cost.Amount.Should().Be(15m);
        order.ShippingSnapshot.EstimatedDeliveryDays.Should().Be(7);
        order.ShippingSnapshot.DestinationZipCode.Should().Be("01000-000");
    }

    [Fact]
    public void Create_WithCoupon_SnapshotsCoupon()
    {
        var categoryId = Guid.NewGuid();
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(price: 100m, categoryId: categoryId);
        var coupon = TestFactories.PercentageCoupon("PROMO10", 10m);

        var order = Order.Create(
            "ORD-2", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(0m), coupon: coupon, now: Now);

        order.CouponSnapshot.Should().NotBeNull();
        order.CouponSnapshot!.Code.Should().Be("PROMO10");
        order.CouponSnapshot.Value.Should().Be(10m);
        order.CouponSnapshot.DiscountAmount.Amount.Should().Be(10m);
        order.Discount.Amount.Should().Be(10m);
    }

    [Fact]
    public void ChangingProductAfterOrder_DoesNotAffectOrderSnapshot()
    {
        var (order, product, _) = CreateOrder();
        var item = order.Items.Single();

        // Produto muda DEPOIS da compra.
        product.Rename("Mouse Pro X");
        product.ChangeSku(new Sku("NEW-SKU"));
        product.ChangePrice(new Money(999m));

        // Pedido permanece com os dados da compra.
        item.ProductName.Should().Be("Mouse Gamer");
        item.ProductSku.Should().Be("MOUSE-001");
        item.UnitPrice.Amount.Should().Be(100m);
        item.LineTotal.Amount.Should().Be(200m);
        order.Total.Amount.Should().Be(215m); // 200 + 15 frete
    }
}
