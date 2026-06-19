using Store.Application.Inventory;
using Store.Domain.Exceptions;
using Store.Domain.Inventory;
using Store.Domain.Orders;
using Store.Domain.Products;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Inventory;

public sealed class InventoryReservationServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private IInventoryReservationService Service() => _host.Resolve<IInventoryReservationService>();

    [Fact]
    public async Task Create_WithinAvailable_AddsActiveReservation()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Reservations.GetActiveReservedQuantityAsync(product.Id, Arg.Any<CancellationToken>()).Returns(3);

        var orderId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        await Service().CreateReservationsForOrderAsync(
            orderId, customerId, "ORD-1", new[] { (product, 5) }, default);

        _host.Reservations.Received(1).Add(Arg.Is<InventoryReservation>(r =>
            r.ProductId == product.Id && r.OrderId == orderId && r.Quantity == 5 && r.IsActive));
        await _host.Reservations.Received(1).LockProductsForUpdateAsync(
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_ExceedingAvailable_ThrowsFriendly()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Reservations.GetActiveReservedQuantityAsync(product.Id, Arg.Any<CancellationToken>()).Returns(8);

        // disponível = 10 - 8 = 2; pedindo 3 → falha.
        await FluentActions.Awaiting(() => Service().CreateReservationsForOrderAsync(
                Guid.NewGuid(), Guid.NewGuid(), "ORD-1", new[] { (product, 3) }, default))
            .Should().ThrowAsync<InsufficientStockException>()
            // ADR-044 — mensagem clara com disponível/solicitado.
            .WithMessage("*Disponível: 2, solicitado: 3*");

        _host.Reservations.DidNotReceive().Add(Arg.Any<InventoryReservation>());
    }

    [Fact]
    public async Task Consume_DecrementsPhysicalAndMarksReservation()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-C", customer, customer.Addresses.Single().Address,
            new[] { (product, 2) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);

        var reservation = new InventoryReservation(product.Id, order.Id, customer.Id, 2,
            ApplicationTestHost.FixedUtcNow, ApplicationTestHost.FixedUtcNow.AddMinutes(15));

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Reservations.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<InventoryReservation>)new List<InventoryReservation> { reservation });

        await Service().ConsumeReservationsAsync(order.Id, default);

        product.Stock.Should().Be(8);
        reservation.Status.Should().Be(ReservationStatus.Consumed);
    }

    [Fact]
    public async Task Release_MarksActiveReservationsReleased()
    {
        var orderId = Guid.NewGuid();
        var reservation = new InventoryReservation(Guid.NewGuid(), orderId, Guid.NewGuid(), 1,
            ApplicationTestHost.FixedUtcNow, ApplicationTestHost.FixedUtcNow.AddMinutes(15));
        _host.Reservations.GetByOrderIdAsync(orderId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<InventoryReservation>)new List<InventoryReservation> { reservation });

        await Service().ReleaseReservationsAsync(orderId, "ORD-1", default);

        reservation.Status.Should().Be(ReservationStatus.Released);
    }

    [Fact]
    public async Task Expire_MarksExpiredAndSaves()
    {
        var reservation = new InventoryReservation(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1,
            ApplicationTestHost.FixedUtcNow.AddMinutes(-30), ApplicationTestHost.FixedUtcNow.AddMinutes(-15));
        _host.Reservations.GetExpiredActiveAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<InventoryReservation>)new List<InventoryReservation> { reservation });

        var count = await Service().ExpireReservationsAsync(100, default);

        count.Should().Be(1);
        reservation.Status.Should().Be(ReservationStatus.Expired);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAvailableStock_IsPhysicalMinusReserved()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Reservations.GetActiveReservedQuantityAsync(product.Id, Arg.Any<CancellationToken>()).Returns(4);

        var available = await Service().GetAvailableStockAsync(product.Id, default);
        available.Should().Be(6);
    }

    [Fact]
    public async Task RestockConsumed_ReturnsPhysicalStock()
    {
        var orderId = Guid.NewGuid();
        var product = TestFactories.SampleProduct(stock: 8);
        var reservation = new InventoryReservation(product.Id, orderId, Guid.NewGuid(), 2,
            ApplicationTestHost.FixedUtcNow, ApplicationTestHost.FixedUtcNow.AddMinutes(15));
        reservation.Consume(ApplicationTestHost.FixedUtcNow);
        _host.Reservations.GetByOrderIdAsync(orderId, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<InventoryReservation>)new List<InventoryReservation> { reservation });
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var restocked = await Service().RestockConsumedAsync(orderId, "ORD-1", isRefund: false, default);

        restocked.Should().Be(1);
        product.Stock.Should().Be(10);
    }
}
