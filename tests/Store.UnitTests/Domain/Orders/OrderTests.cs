using Store.Domain.Exceptions;
using Store.Domain.Orders;
using Store.Domain.Products;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Orders;

public class OrderTests
{
    private static Order BuildOrder(Money? shipping = null, params (Product, int)[] items)
    {
        var customer = SampleCustomer();
        var fixedItems = items.Length == 0
            ? new[] { (SampleProduct(price: 50m, stock: 10), 2) }
            : items;
        return Order.Create(
            "ORD-0001",
            customer,
            SampleAddress(),
            fixedItems,
            shipping ?? new Money(15m));
    }

    [Fact]
    public void Create_Valid_BuildsOrderWithEvent()
    {
        var product = SampleProduct(price: 50m, stock: 10);
        var order = BuildOrder(new Money(15m), (product, 2));

        order.Status.Should().Be(OrderStatus.Created);
        order.Items.Should().ContainSingle();
        order.Subtotal.Should().Be(new Money(100m));
        order.ShippingCost.Should().Be(new Money(15m));
        order.Discount.Should().Be(Money.Zero());
        order.Total.Should().Be(new Money(115m));
        order.DomainEvents.Should().ContainSingle(e => e is OrderCreatedDomainEvent);
    }

    [Fact]
    public void Create_NoItems_Throws()
    {
        var act = () => Order.Create("ORD-1", SampleCustomer(), SampleAddress(),
            Array.Empty<(Product, int)>(), new Money(10m));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_InactiveProduct_Throws()
    {
        var product = SampleProduct();
        product.Deactivate();
        var act = () => BuildOrder(new Money(0m), (product, 1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_NotEnoughStock_ThrowsInsufficientStock()
    {
        var product = SampleProduct(stock: 1);
        var act = () => BuildOrder(new Money(0m), (product, 5));
        act.Should().Throw<InsufficientStockException>();
    }

    [Fact]
    public void Create_NegativeShipping_Throws()
    {
        var act = () => BuildOrder(new Money(-5m));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_BlankOrderNumber_Throws()
    {
        var act = () => Order.Create(" ", SampleCustomer(), SampleAddress(),
            new[] { (SampleProduct(), 1) }, new Money(0m));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_WithCoupon_AppliesDiscountAndStoresCode()
    {
        var product = SampleProduct(price: 100m, stock: 10);
        var coupon = PercentageCoupon(percent: 10m);
        var order = Order.Create("ORD-1", SampleCustomer(), SampleAddress(),
            new[] { (product, 2) }, new Money(15m), coupon);

        order.Subtotal.Should().Be(new Money(200m));
        order.Discount.Should().Be(new Money(20m));
        order.Total.Should().Be(new Money(195m));
        order.CouponCode.Should().Be("PROMO10");
    }

    [Fact]
    public void Create_DiscountLargerThanSubtotalPlusShipping_TotalNotNegative()
    {
        var product = SampleProduct(price: 10m, stock: 1);
        var coupon = FixedCoupon(amount: 1000m);
        var order = Order.Create("ORD-1", SampleCustomer(), SampleAddress(),
            new[] { (product, 1) }, new Money(0m), coupon);

        order.Total.IsNegative.Should().BeFalse();
        order.Total.Amount.Should().BeGreaterThanOrEqualTo(0m);
    }

    [Fact]
    public void Create_ExpiredCoupon_Throws()
    {
        var coupon = PercentageCoupon(expiresAt: DateTime.UtcNow.AddDays(-1));
        var act = () => Order.Create("ORD-1", SampleCustomer(), SampleAddress(),
            new[] { (SampleProduct(), 1) }, new Money(0m), coupon);
        act.Should().Throw<InvalidCouponException>();
    }

    [Fact]
    public void Transition_CreatedToAwaitingPayment_Allowed()
    {
        var order = BuildOrder();
        order.MarkAsAwaitingPayment();
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
    }

    [Fact]
    public void Transition_AwaitingPaymentToPaid_RaisesOrderPaidEvent()
    {
        var order = BuildOrder();
        order.MarkAsAwaitingPayment();
        order.ClearDomainEvents();
        order.MarkAsPaid();

        order.Status.Should().Be(OrderStatus.Paid);
        order.DomainEvents.Should().ContainSingle(e => e is OrderPaidDomainEvent);
    }

    [Fact]
    public void Transition_Cancel_RaisesOrderCanceledEvent()
    {
        var order = BuildOrder();
        order.ClearDomainEvents();
        order.Cancel("desistencia");

        order.Status.Should().Be(OrderStatus.Canceled);
        order.DomainEvents.Should().ContainSingle(e => e is OrderCanceledDomainEvent);
    }

    [Fact]
    public void Transition_PaidToCreated_NotAllowed()
    {
        var order = BuildOrder();
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();

        var act = () => order.MarkAsAwaitingPayment();
        act.Should().Throw<InvalidOrderStatusTransitionException>();
    }

    [Fact]
    public void Transition_DeliveredCannotBeCanceled()
    {
        var order = BuildOrder();
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        order.StartPreparing();
        order.Ship();
        order.MarkAsDelivered();

        var act = () => order.Cancel();
        act.Should().Throw<InvalidOrderStatusTransitionException>();
    }

    [Fact]
    public void Transition_ShipBeforePaid_NotAllowed()
    {
        var order = BuildOrder();
        var act = () => order.Ship();
        act.Should().Throw<InvalidOrderStatusTransitionException>();
    }

    [Fact]
    public void Transition_CanceledIsTerminal()
    {
        var order = BuildOrder();
        order.Cancel();
        var act = () => order.MarkAsPaid();
        act.Should().Throw<InvalidOrderStatusTransitionException>();
    }
}
