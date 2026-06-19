using Store.Domain.Exceptions;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Domain.Orders;

public sealed class OrderInvoiceStatusTests
{
    private static Order PaidPreparingOrder()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-1", customer, TestFactories.SampleAddress(),
            new[] { (product, 1) }, new Money(10m));
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        order.StartPreparing();
        order.ClearDomainEvents();
        return order;
    }

    [Fact]
    public void Preparing_To_AwaitingInvoice_To_InvoiceIssued_To_Shipped_IsAllowed()
    {
        var order = PaidPreparingOrder();

        order.MarkAsAwaitingInvoice();
        order.Status.Should().Be(OrderStatus.AwaitingInvoice);
        order.DomainEvents.Should().ContainSingle(e => e is OrderInvoicePendingDomainEvent);

        order.MarkInvoiceIssued();
        order.Status.Should().Be(OrderStatus.InvoiceIssued);
        order.DomainEvents.Should().Contain(e => e is OrderInvoiceIssuedDomainEvent);

        order.Ship();
        order.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public void Preparing_CanStillShipDirectly_WithoutInvoice()
    {
        var order = PaidPreparingOrder();
        order.Ship();
        order.Status.Should().Be(OrderStatus.Shipped);
    }

    [Fact]
    public void InvoiceIssued_CannotGoBackToAwaitingInvoice()
    {
        var order = PaidPreparingOrder();
        order.MarkAsAwaitingInvoice();
        order.MarkInvoiceIssued();

        FluentActions.Invoking(() => order.MarkAsAwaitingInvoice())
            .Should().Throw<InvalidOrderStatusTransitionException>();
    }

    [Fact]
    public void AwaitingInvoice_CanBeCanceled()
    {
        var order = PaidPreparingOrder();
        order.MarkAsAwaitingInvoice();
        order.Cancel("teste");
        order.Status.Should().Be(OrderStatus.Canceled);
    }
}
