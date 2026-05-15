using Store.Domain.Exceptions;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Payments;

public class PaymentTests
{
    private static Payment New(decimal amount = 100m) =>
        new(Guid.NewGuid(), new Money(amount), "CreditCard");

    [Fact]
    public void Constructor_Valid_BuildsPending()
    {
        var p = New();
        p.Status.Should().Be(PaymentStatus.Pending);
        p.Amount.Should().Be(new Money(100m));
        p.Method.Should().Be("CreditCard");
    }

    [Fact]
    public void Constructor_EmptyOrderId_Throws()
    {
        var act = () => new Payment(Guid.Empty, new Money(10m), "Pix");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_ZeroAmount_Throws()
    {
        var act = () => new Payment(Guid.NewGuid(), new Money(0m), "Pix");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_NegativeAmount_Throws()
    {
        var act = () => new Payment(Guid.NewGuid(), new Money(-5m), "Pix");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_BlankMethod_Throws()
    {
        var act = () => new Payment(Guid.NewGuid(), new Money(10m), " ");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Approve_FromPending_RaisesEvent()
    {
        var p = New();
        p.Approve();
        p.Status.Should().Be(PaymentStatus.Approved);
        p.DomainEvents.Should().ContainSingle(e => e is PaymentApprovedDomainEvent);
        p.ProcessedAt.Should().NotBeNull();
    }

    [Fact]
    public void Refuse_RequiresReason()
    {
        var p = New();
        var act = () => p.Refuse(" ");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Refuse_FromPending_StoresReason()
    {
        var p = New();
        p.Refuse("cartão recusado");
        p.Status.Should().Be(PaymentStatus.Refused);
        p.RefusalReason.Should().Be("cartão recusado");
    }

    [Fact]
    public void Refund_FromApproved_Allowed()
    {
        var p = New();
        p.Approve();
        p.Refund();
        p.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public void Refund_FromPending_NotAllowed()
    {
        var p = New();
        var act = () => p.Refund();
        act.Should().Throw<InvalidPaymentStatusTransitionException>();
    }

    [Fact]
    public void Approve_Twice_NotAllowed()
    {
        var p = New();
        p.Approve();
        var act = () => p.Approve();
        act.Should().Throw<InvalidPaymentStatusTransitionException>();
    }

    [Fact]
    public void Refused_IsTerminal()
    {
        var p = New();
        p.Refuse("rejeitado");
        var act = () => p.Approve();
        act.Should().Throw<InvalidPaymentStatusTransitionException>();
    }
}
