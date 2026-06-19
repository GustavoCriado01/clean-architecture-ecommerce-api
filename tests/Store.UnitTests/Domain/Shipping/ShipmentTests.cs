using Store.Domain.Exceptions;
using Store.Domain.Shipping;

namespace Store.UnitTests.Domain.Shipping;

public class ShipmentTests
{
    private static readonly DateTime Now = new(2026, 6, 9, 12, 0, 0, DateTimeKind.Utc);

    private static Shipment NewPending() => Shipment.RequestCreation(Guid.NewGuid(), Now);

    [Fact]
    public void RequestCreation_StartsPendingCreation()
    {
        var s = NewPending();
        s.Status.Should().Be(ShipmentStatus.PendingCreation);
        s.RetryCount.Should().Be(0);
    }

    [Fact]
    public void MarkCreated_SetsExternalIdAndTracking()
    {
        var s = NewPending();
        s.MarkCreated("SHIP-1", "BR123", Now);
        s.Status.Should().Be(ShipmentStatus.Created);
        s.ExternalShipmentId.Should().Be("SHIP-1");
        s.TrackingCode.Should().Be("BR123");
    }

    [Fact]
    public void CreationFailed_CanRetry_IncrementsRetryCount()
    {
        var s = NewPending();
        s.MarkCreationFailed("provider down", Now);
        s.Status.Should().Be(ShipmentStatus.CreationFailed);
        s.RetryCreation(Now);
        s.Status.Should().Be(ShipmentStatus.PendingCreation);
        s.RetryCount.Should().Be(1);
    }

    [Fact]
    public void Created_RequestCancel_ThenMarkCancelled()
    {
        var s = NewPending();
        s.MarkCreated("SHIP-1", null, Now);
        s.RequestCancel(Now);
        s.Status.Should().Be(ShipmentStatus.CancelRequested);
        s.MarkCancelled(Now);
        s.Status.Should().Be(ShipmentStatus.Cancelled);
        s.IsTerminal().Should().BeTrue();
    }

    [Fact]
    public void CancelRequested_CanFail_ThenManualReview()
    {
        var s = NewPending();
        s.MarkCreated("SHIP-1", null, Now);
        s.RequestCancel(Now);
        s.MarkCancelFailed("provider erro", Now);
        s.Status.Should().Be(ShipmentStatus.CancelFailed);
        s.FlagForManualReview("ainda falhando", Now);
        s.Status.Should().Be(ShipmentStatus.RequiresManualReview);
    }

    [Fact]
    public void Shipped_CannotBeCancelled()
    {
        var s = NewPending();
        s.MarkCreated("SHIP-1", null, Now);
        s.MarkShipped(Now);
        var act = () => s.RequestCancel(Now);
        act.Should().Throw<DomainException>();
    }
}
