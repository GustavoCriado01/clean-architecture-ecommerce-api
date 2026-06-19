using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Payments.Services;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.UnitTests.Application._Infra;

namespace Store.UnitTests.Application.Payments;

/// <summary>
/// Estorno resiliente (ADR-039): timeout/transitório mantém RefundPending (não
/// marca falha); recusa definitiva → RefundFailed; sucesso → Refunded.
/// </summary>
public sealed class PaymentRefundServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private static Payment ApprovedPayment()
    {
        var payment = new Payment(Guid.NewGuid(), new Money(100m), "CreditCard", ApplicationTestHost.FixedUtcNow);
        payment.Approve(ApplicationTestHost.FixedUtcNow);
        return payment;
    }

    [Fact]
    public async Task Transient_KeepsRefundPending_ReturnsFalse()
    {
        _host.PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<PaymentRefundResult>>(_ => throw new TransientIntegrationException("timeout"));
        var sut = _host.Resolve<IPaymentRefundService>();
        var payment = ApprovedPayment();

        var ok = await sut.TryRefundAsync(payment, payment.OrderId, CancellationToken.None);

        ok.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.RefundPending); // NÃO RefundFailed
    }

    [Fact]
    public async Task DefiniteDenial_MarksRefundFailed()
    {
        _host.PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentRefundResult(false, null, "recusado pela adquirente"));
        var sut = _host.Resolve<IPaymentRefundService>();
        var payment = ApprovedPayment();

        var ok = await sut.TryRefundAsync(payment, payment.OrderId, CancellationToken.None);

        ok.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.RefundFailed);
    }

    [Fact]
    public async Task Success_ConfirmsRefund()
    {
        _host.PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentRefundResult(true, "RFND-1", null));
        var sut = _host.Resolve<IPaymentRefundService>();
        var payment = ApprovedPayment();

        var ok = await sut.TryRefundAsync(payment, payment.OrderId, CancellationToken.None);

        ok.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Refunded);
    }

    [Fact]
    public async Task Retry_OnAlreadyPending_DoesNotThrow()
    {
        _host.PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<PaymentRefundResult>>(_ => throw new TransientIntegrationException("timeout"));
        var sut = _host.Resolve<IPaymentRefundService>();
        var payment = ApprovedPayment();

        await sut.TryRefundAsync(payment, payment.OrderId, CancellationToken.None);
        var act = () => sut.TryRefundAsync(payment, payment.OrderId, CancellationToken.None);

        await act.Should().NotThrowAsync();
        payment.Status.Should().Be(PaymentStatus.RefundPending);
    }
}
