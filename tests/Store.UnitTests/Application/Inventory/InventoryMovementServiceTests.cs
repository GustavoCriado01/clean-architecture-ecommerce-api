using Store.Application.Inventory;
using Store.Domain.Inventory;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Inventory;

public sealed class InventoryMovementServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private IInventoryMovementService Service() => _host.Resolve<IInventoryMovementService>();

    private static InventoryReservation Reservation(Guid productId, Guid orderId, int qty) =>
        new(productId, orderId, Guid.NewGuid(), qty,
            ApplicationTestHost.FixedUtcNow, ApplicationTestHost.FixedUtcNow.AddMinutes(15));

    [Fact]
    public async Task InitialStock_RecordsPositiveWithSnapshots()
    {
        var product = TestFactories.SampleProduct(sku: "ABC-1", stock: 5);

        await Service().RecordInitialStockAsync(product, default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.InitialStock &&
            m.QuantityChange == 5 &&
            m.PhysicalBefore == 0 && m.PhysicalAfter == 5 &&
            m.ProductSkuSnapshot == "ABC-1" && m.ProductId == product.Id));
    }

    [Fact]
    public async Task ManualAdjustment_Positive_RecordsDelta()
    {
        var product = TestFactories.SampleProduct(stock: 15);
        await Service().RecordManualAdjustmentAsync(product, physicalBefore: 10, physicalAfter: 15, "Entrada", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.ManualAdjustment &&
            m.QuantityChange == 5 && m.Reason == "Entrada"));
    }

    [Fact]
    public async Task ManualAdjustment_Negative_RecordsDelta()
    {
        var product = TestFactories.SampleProduct(stock: 8);
        await Service().RecordManualAdjustmentAsync(product, physicalBefore: 15, physicalAfter: 8, "Avaria", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.QuantityChange == -7 && m.Reason == "Avaria"));
    }

    [Fact]
    public async Task ReservationCreated_ReducesAvailable_NotPhysical()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        var reservation = Reservation(product.Id, Guid.NewGuid(), 2);

        await Service().RecordReservationCreatedAsync(product, reservation, reservedBefore: 3, "ORD-1", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.ReservationCreated &&
            m.QuantityChange == -2 &&
            m.PhysicalBefore == 10 && m.PhysicalAfter == 10 &&
            m.ReservedBefore == 3 && m.ReservedAfter == 5 &&
            m.AvailableBefore == 7 && m.AvailableAfter == 5));
    }

    [Fact]
    public async Task ReservationReleased_RestoresAvailable()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        var reservation = Reservation(product.Id, Guid.NewGuid(), 2);

        await Service().RecordReservationReleasedAsync(product, reservation, reservedBefore: 5, "ORD-1", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.ReservationReleased &&
            m.QuantityChange == 2 && m.ReservedBefore == 5 && m.ReservedAfter == 3));
    }

    [Fact]
    public async Task ReservationExpired_RestoresAvailable()
    {
        var product = TestFactories.SampleProduct(stock: 10);
        var reservation = Reservation(product.Id, Guid.NewGuid(), 1);

        await Service().RecordReservationExpiredAsync(product, reservation, reservedBefore: 1, default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.ReservationExpired && m.QuantityChange == 1));
    }

    [Fact]
    public async Task ReservationConsumed_ReducesPhysical()
    {
        var product = TestFactories.SampleProduct(stock: 8);
        var reservation = Reservation(product.Id, Guid.NewGuid(), 2);

        await Service().RecordReservationConsumedAsync(product, reservation, physicalBefore: 10, reservedBefore: 2, "ORD-1", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.ReservationConsumed &&
            m.QuantityChange == -2 &&
            m.PhysicalBefore == 10 && m.PhysicalAfter == 8 &&
            m.ReservedBefore == 2 && m.ReservedAfter == 0));
    }

    [Fact]
    public async Task Cancellation_RecordsPositivePhysical()
    {
        var product = TestFactories.SampleProduct(stock: 12);
        await Service().RecordCancellationAsync(product, quantity: 2, physicalBefore: 10, Guid.NewGuid(), "ORD-9", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.Cancellation &&
            m.QuantityChange == 2 && m.PhysicalBefore == 10 && m.PhysicalAfter == 12 &&
            m.OrderNumber == "ORD-9"));
    }

    [Fact]
    public async Task Refund_RecordsPositivePhysical()
    {
        var product = TestFactories.SampleProduct(stock: 11);
        await Service().RecordRefundAsync(product, quantity: 1, physicalBefore: 10, Guid.NewGuid(), "ORD-9", default);

        _host.Movements.Received(1).Add(Arg.Is<InventoryMovement>(m =>
            m.MovementType == MovementType.Refund && m.QuantityChange == 1));
    }
}
