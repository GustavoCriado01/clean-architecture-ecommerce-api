using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using static Store.UnitTests.Domain.TestFactories;

namespace Store.UnitTests.Domain.Orders;

/// <summary>
/// ADR-048: janela de cancelamento pelo cliente (antes do envio) e UpdatedAt.
/// </summary>
public class OrderCancellationWindowTests
{
    private static Order NewOrder() =>
        Order.Create("ORD-9001", SampleCustomer(), SampleAddress(),
            new[] { (SampleProduct(price: 50m, stock: 10), 1) }, new Money(10m));

    [Fact]
    public void CanBeCanceledByCustomer_BeforeShipment_IsTrue()
    {
        var order = NewOrder();
        order.CanBeCanceledByCustomer.Should().BeTrue(); // Created

        order.MarkAsAwaitingPayment();
        order.CanBeCanceledByCustomer.Should().BeTrue();

        order.MarkAsPaid();
        order.CanBeCanceledByCustomer.Should().BeTrue();

        order.StartPreparing();
        order.CanBeCanceledByCustomer.Should().BeTrue();
    }

    [Fact]
    public void CanBeCanceledByCustomer_AfterShipment_IsFalse()
    {
        var order = NewOrder();
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        order.StartPreparing();
        order.Ship();

        order.HasShipped.Should().BeTrue();
        order.CanBeCanceledByCustomer.Should().BeFalse();
    }

    [Fact]
    public void UpdatedAt_AdvancesOnTransition()
    {
        var order = NewOrder();
        var created = order.UpdatedAt;
        order.UpdatedAt.Should().Be(order.CreatedAt);

        order.MarkAsAwaitingPayment();
        order.UpdatedAt.Should().BeOnOrAfter(created);
    }
}
