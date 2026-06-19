using NSubstitute;
using Store.Application.Abstractions.Services;
using Store.Application.Payments.Commands;
using Store.Application.Payments.Services;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Payments;

/// <summary>
/// Cenários de resiliência da aprovação de pagamento (ADR-034): aprovação tardia
/// não reabre pedido, gera issue e tenta estorno; idempotência de webhook.
/// </summary>
public sealed class PaymentApprovalScenariosTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private (Order order, Payment payment) Setup(OrderStatus status)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);

        foreach (var t in TransitionsTo(status)) t(order);

        var payment = new Payment(order.Id, order.Total, "Pix", ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        return (order, payment);
    }

    private static IEnumerable<Action<Order>> TransitionsTo(OrderStatus status) => status switch
    {
        OrderStatus.AwaitingPayment => new Action<Order>[] { o => o.MarkAsAwaitingPayment() },
        OrderStatus.Canceled => new Action<Order>[] { o => o.MarkAsAwaitingPayment(), o => o.Cancel() },
        OrderStatus.Expired => new Action<Order>[] { o => o.MarkAsAwaitingPayment(), o => o.Expire() },
        _ => Array.Empty<Action<Order>>(),
    };

    [Fact]
    public async Task ApprovedAfterCancellation_DoesNotReopen_CreatesIssue_AutoRefunds()
    {
        var (order, payment) = Setup(OrderStatus.Canceled);

        await _host.CommandHandler<SimulatePaymentApprovalCommand>()
            .HandleAsync(new SimulatePaymentApprovalCommand(payment.Id), default);

        order.Status.Should().Be(OrderStatus.Canceled); // NÃO reabriu
        payment.Status.Should().Be(PaymentStatus.Refunded); // estorno automático
        _host.OperationalIssues.Received(1).Add(Arg.Is<OrderOperationalIssue>(
            i => i.IssueType == OperationalIssueType.PaymentApprovedAfterCancellation));
    }

    [Fact]
    public async Task ApprovedAfterCancellation_RefundFails_LeavesIssueOpenAndPaymentRefundFailed()
    {
        var (_, payment) = Setup(OrderStatus.Canceled);
        _host.PaymentGateway
            .RefundAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentRefundResult(false, null, "recusado"));

        await _host.CommandHandler<SimulatePaymentApprovalCommand>()
            .HandleAsync(new SimulatePaymentApprovalCommand(payment.Id), default);

        payment.Status.Should().Be(PaymentStatus.RefundFailed);
        _host.OperationalIssues.Received(1).Add(Arg.Any<OrderOperationalIssue>());
    }

    [Fact]
    public async Task ApprovedAfterReservationExpired_DoesNotConsume_CreatesIssue()
    {
        // Pedido aguardando pagamento mas SEM reserva ativa (default do host).
        var (order, payment) = Setup(OrderStatus.AwaitingPayment);

        await _host.CommandHandler<SimulatePaymentApprovalCommand>()
            .HandleAsync(new SimulatePaymentApprovalCommand(payment.Id), default);

        order.Status.Should().Be(OrderStatus.AwaitingPayment); // NÃO virou Paid
        _host.OperationalIssues.Received(1).Add(Arg.Is<OrderOperationalIssue>(
            i => i.IssueType == OperationalIssueType.PaymentApprovedAfterReservationExpired));
    }

    [Fact]
    public async Task DuplicateWebhookEvent_IsIdempotentNoOp()
    {
        var approval = _host.Resolve<IPaymentApprovalService>();
        _host.Idempotency
            .HasProcessedAsync("stripe", "evt_1", Arg.Any<CancellationToken>())
            .Returns(true);

        await approval.ApproveAsync(
            new PaymentApprovalRequest(Guid.NewGuid(), Provider: "stripe", ProviderEventId: "evt_1", EventType: "payment.approved"),
            default);

        // Não carregou pagamento nem salvou nada.
        await _host.Payments.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
