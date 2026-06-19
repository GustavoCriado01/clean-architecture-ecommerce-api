using Store.Domain.Exceptions;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Domain.Orders;

public sealed class OrderTrackingCodeTests
{
    private static Order BuildOrder(OrderStatus targetStatus)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-TC", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);

        if (targetStatus is OrderStatus.Created) return order;
        order.MarkAsAwaitingPayment();
        if (targetStatus is OrderStatus.AwaitingPayment) return order;
        order.MarkAsPaid();
        if (targetStatus is OrderStatus.Paid) return order;
        order.StartPreparing();
        if (targetStatus is OrderStatus.Preparing) return order;
        order.Ship();
        return order;
    }

    [Theory]
    [InlineData(OrderStatus.Created)]
    [InlineData(OrderStatus.AwaitingPayment)]
    [InlineData(OrderStatus.Paid)]
    public void SetTrackingCode_BeforePreparing_Throws(OrderStatus status)
    {
        var order = BuildOrder(status);
        FluentActions.Invoking(() => order.SetTrackingCode("BR12345"))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void SetTrackingCode_AfterPreparing_PersistsValue()
    {
        var order = BuildOrder(OrderStatus.Preparing);
        order.SetTrackingCode("BR123ABC");
        order.TrackingCode.Should().Be("BR123ABC");
    }

    [Fact]
    public void SetTrackingCode_Empty_Throws()
    {
        var order = BuildOrder(OrderStatus.Preparing);
        FluentActions.Invoking(() => order.SetTrackingCode("   "))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void Ship_AfterTrackingCodeSet_PublishesEventWithCode()
    {
        var order = BuildOrder(OrderStatus.Preparing);
        order.SetTrackingCode("BR999");

        order.Ship();

        var shipped = order.DomainEvents.OfType<OrderShippedDomainEvent>().Single();
        shipped.TrackingCode.Should().Be("BR999");
    }
}
