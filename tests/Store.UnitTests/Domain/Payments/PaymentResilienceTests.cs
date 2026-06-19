using Store.Domain.Exceptions;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;

namespace Store.UnitTests.Domain.Payments;

public class PaymentResilienceTests
{
    private static Payment NewApproved()
    {
        var p = new Payment(Guid.NewGuid(), new Money(100m), "CreditCard");
        p.Approve();
        return p;
    }

    [Fact]
    public void BeginRefund_ThenConfirm_EndsRefunded()
    {
        var p = NewApproved();
        p.BeginRefund();
        p.Status.Should().Be(PaymentStatus.RefundPending);
        p.ConfirmRefund();
        p.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public void BeginRefund_ThenFail_SetsRefundFailedWithReason()
    {
        var p = NewApproved();
        p.BeginRefund();
        p.FailRefund("gateway recusou");
        p.Status.Should().Be(PaymentStatus.RefundFailed);
        p.RefundFailureReason.Should().Be("gateway recusou");
    }

    [Fact]
    public void RefundFailed_CanRetry_ThenConfirm()
    {
        var p = NewApproved();
        p.BeginRefund();
        p.FailRefund("erro");
        p.BeginRefund(); // retry
        p.ConfirmRefund();
        p.Status.Should().Be(PaymentStatus.Refunded);
        p.RefundFailureReason.Should().BeNull();
    }

    [Fact]
    public void ApproveLate_FromPending_DoesNotRaiseApprovedEvent()
    {
        var p = new Payment(Guid.NewGuid(), new Money(50m), "Pix");
        p.ApproveLate();
        p.Status.Should().Be(PaymentStatus.LateApproved);
        p.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Refused_CannotBeApprovedLater()
    {
        var p = new Payment(Guid.NewGuid(), new Money(50m), "Pix");
        p.Refuse("saldo");
        var act = () => p.Approve();
        act.Should().Throw<InvalidPaymentStatusTransitionException>();
    }

    [Fact]
    public void Refunded_IsTerminal()
    {
        var p = NewApproved();
        p.Refund();
        p.CanTransitionTo(PaymentStatus.Approved).Should().BeFalse();
    }

    [Fact]
    public void LateApproved_CanGoToRefundPending()
    {
        var p = new Payment(Guid.NewGuid(), new Money(50m), "Pix");
        p.ApproveLate();
        p.CanTransitionTo(PaymentStatus.RefundPending).Should().BeTrue();
    }

    [Fact]
    public void SetPaymentSnapshot_KeepsOnlySafeCardData_TrimsLast4()
    {
        var p = new Payment(Guid.NewGuid(), new Money(50m), "CreditCard");
        p.SetPaymentSnapshot("Vault", installments: 3, cardBrand: "Visa", cardLast4: "4111111111111111");

        p.Provider.Should().Be("Vault");
        p.Installments.Should().Be(3);
        p.CardBrand.Should().Be("Visa");
        // Nunca armazena o PAN completo — apenas os 4 últimos dígitos.
        p.CardLast4.Should().Be("1111");
    }
}
