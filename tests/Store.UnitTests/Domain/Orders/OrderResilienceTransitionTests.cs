using Store.Domain.Customers;
using Store.Domain.Exceptions;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Domain.Orders;

public class OrderResilienceTransitionTests
{
    private static Order NewOrder()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        return Order.Create("ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m));
    }

    [Fact]
    public void AwaitingPayment_CanExpire()
    {
        var o = NewOrder();
        o.MarkAsAwaitingPayment();
        o.Expire();
        o.Status.Should().Be(OrderStatus.Expired);
    }

    [Fact]
    public void Expired_IsTerminal_CannotBePaid()
    {
        var o = NewOrder();
        o.MarkAsAwaitingPayment();
        o.Expire();
        o.CanTransitionTo(OrderStatus.Paid).Should().BeFalse();
        var act = () => o.MarkAsPaid();
        act.Should().Throw<InvalidOrderStatusTransitionException>();
    }

    [Fact]
    public void Paid_CanFlagForManualReview_WithoutCancelling()
    {
        var o = NewOrder();
        o.MarkAsAwaitingPayment();
        o.MarkAsPaid();
        o.FlagForManualReview("frete falhou");
        o.Status.Should().Be(OrderStatus.RequiresManualReview);
    }

    [Fact]
    public void ManualReview_CanResumeToPreparing_OrCancel()
    {
        var o = NewOrder();
        o.MarkAsAwaitingPayment();
        o.MarkAsPaid();
        o.FlagForManualReview();
        o.CanTransitionTo(OrderStatus.Preparing).Should().BeTrue();
        o.CanTransitionTo(OrderStatus.Canceled).Should().BeTrue();
    }

    [Fact]
    public void Cancelled_CannotBeReopenedToPaid()
    {
        var o = NewOrder();
        o.MarkAsAwaitingPayment();
        o.Cancel();
        o.CanTransitionTo(OrderStatus.Paid).Should().BeFalse();
    }

    [Fact]
    public void Created_CanFailTechnically()
    {
        var o = NewOrder();
        o.Fail("checkout error");
        o.Status.Should().Be(OrderStatus.Failed);
        o.CanTransitionTo(OrderStatus.Paid).Should().BeFalse();
    }
}
