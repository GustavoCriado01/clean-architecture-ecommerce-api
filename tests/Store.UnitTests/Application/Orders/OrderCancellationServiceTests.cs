using Store.Application.Orders.Commands;
using Store.Application.Orders.Services;
using Store.Domain.Customers;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Orders;

// BUGFIX SPRINT — testes da regra "cancelar pedido reembolsa pagamento ativo".
//
// Cobertura:
//   1. Cliente cancela pedido pago → pedido Cancelled + pagamento Refunded.
//   2. Cliente cancela pedido com pagamento pendente → só pedido Cancelled.
//   3. Cliente cancela pedido cujo pagamento já foi reembolsado → sem novo refund.
//   4. Admin cancela pedido pago (via ChangeOrderStatusCommand) → refund automático.
//   5. Admin cancela pedido com pagamento pendente → sem refund.
//   6. Idempotência: tentar cancelar duas vezes não gera múltiplos refunds.
//   7. Pedido cancelado sem pagamento associado → só pedido Cancelled.
public sealed class OrderCancellationServiceTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();
    public void Dispose() => _host.Dispose();

    private (Order Order, Customer Customer) BuildOrder(OrderStatus targetStatus)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create(
            "ORD-1",
            customer,
            customer.Addresses.Single().Address,
            new[] { (product, 1) },
            new Money(5m),
            null,
            ApplicationTestHost.FixedUtcNow);

        switch (targetStatus)
        {
            case OrderStatus.Created:
                break;
            case OrderStatus.AwaitingPayment:
                order.MarkAsAwaitingPayment();
                break;
            case OrderStatus.Paid:
                order.MarkAsAwaitingPayment();
                order.MarkAsPaid();
                break;
            case OrderStatus.Preparing:
                order.MarkAsAwaitingPayment();
                order.MarkAsPaid();
                order.StartPreparing();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(targetStatus));
        }

        return (order, customer);
    }

    private Payment BuildPayment(Order order, PaymentStatus targetStatus)
    {
        var payment = new Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        switch (targetStatus)
        {
            case PaymentStatus.Pending:
                break;
            case PaymentStatus.Approved:
                payment.Approve(ApplicationTestHost.FixedUtcNow);
                break;
            case PaymentStatus.Refused:
                payment.Refuse("recusado em teste", ApplicationTestHost.FixedUtcNow);
                break;
            case PaymentStatus.Refunded:
                payment.Approve(ApplicationTestHost.FixedUtcNow);
                payment.Refund(ApplicationTestHost.FixedUtcNow);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(targetStatus));
        }
        return payment;
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 1 — cliente cancela pedido pago → refund automático.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CustomerCancel_PaidOrder_RefundsPaymentAutomatically()
    {
        var (order, _) = BuildOrder(OrderStatus.Paid);
        var payment = BuildPayment(order, PaymentStatus.Approved);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(new CancelOrderCommand(order.Id, "cliente desistiu"), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Refunded);
        _host.Orders.Received(1).Update(order);
        _host.Payments.Received(1).Update(payment);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 2 — pagamento pendente: cancelar pedido NÃO reembolsa.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CustomerCancel_OrderWithPendingPayment_KeepsPaymentPending()
    {
        var (order, _) = BuildOrder(OrderStatus.AwaitingPayment);
        var payment = BuildPayment(order, PaymentStatus.Pending);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(new CancelOrderCommand(order.Id, null), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Pending);
        _host.Payments.DidNotReceive().Update(Arg.Any<Payment>());
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 3 — pagamento já reembolsado: cancelar pedido não gera novo refund.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CustomerCancel_OrderWithAlreadyRefundedPayment_DoesNotRefundAgain()
    {
        // O pedido aqui ainda não foi cancelado, mas o pagamento já está Refunded
        // por algum fluxo anterior. Garante que a cascata é idempotente: o
        // serviço NÃO tenta chamar Refund() de novo (o que lançaria
        // InvalidPaymentStatusTransitionException).
        var (order, _) = BuildOrder(OrderStatus.AwaitingPayment);
        var payment = BuildPayment(order, PaymentStatus.Refunded);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(new CancelOrderCommand(order.Id, null), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Refunded); // estado intocado
        _host.Payments.DidNotReceive().Update(Arg.Any<Payment>());
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 4 — admin cancela pedido pago (via ChangeOrderStatusCommand).
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task AdminChangeStatus_ToCanceled_RefundsApprovedPayment()
    {
        var (order, _) = BuildOrder(OrderStatus.Paid);
        var payment = BuildPayment(order, PaymentStatus.Approved);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.Canceled), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Refunded);
        _host.Payments.Received(1).Update(payment);
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 5 — admin cancela pedido com pagamento pendente: sem refund.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task AdminChangeStatus_ToCanceled_WithPendingPayment_KeepsPaymentPending()
    {
        var (order, _) = BuildOrder(OrderStatus.AwaitingPayment);
        var payment = BuildPayment(order, PaymentStatus.Pending);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.Canceled), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Pending);
        _host.Payments.DidNotReceive().Update(Arg.Any<Payment>());
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 6 — idempotência: segunda chamada falha no domínio (pedido já
    // cancelado) sem provocar um segundo refund.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CancelTwice_OnlyOneRefundIsApplied()
    {
        var (order, _) = BuildOrder(OrderStatus.Paid);
        var payment = BuildPayment(order, PaymentStatus.Approved);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var service = _host.Resolve<IOrderCancellationService>();
        await service.CancelWithAutoRefundAsync(order.Id, null, isRefund: false, default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(PaymentStatus.Refunded);
        _host.Payments.Received(1).Update(payment);

        // Segunda chamada: o pedido já está Canceled → domínio lança
        // InvalidOrderStatusTransitionException e nada mais muda.
        await FluentActions.Awaiting(() =>
                service.CancelWithAutoRefundAsync(order.Id, null, isRefund: false, default))
            .Should().ThrowAsync<Store.Domain.Exceptions.InvalidOrderStatusTransitionException>();

        // Garantia explícita: o pagamento ficou no estado final e não houve
        // segundo Update no repositório.
        payment.Status.Should().Be(PaymentStatus.Refunded);
        _host.Payments.Received(1).Update(payment);
    }

    // ────────────────────────────────────────────────────────────────
    // Cenário 7 — pedido sem pagamento associado: cancela normalmente.
    // ────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CustomerCancel_OrderWithoutPayment_OnlyCancelsOrder()
    {
        var (order, _) = BuildOrder(OrderStatus.Created);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns((Payment?)null);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(new CancelOrderCommand(order.Id, null), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        _host.Payments.DidNotReceive().Update(Arg.Any<Payment>());
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
