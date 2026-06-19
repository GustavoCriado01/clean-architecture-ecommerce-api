using FluentValidation;
using Store.Application.Common;
using Store.Application.Payments.Commands;
using Store.Application.Payments.Dtos;
using Store.Application.Payments.Queries;
using Store.Domain.Customers;
using Store.Domain.Inventory;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Payments;

public sealed class PaymentHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private Order BuildOrderInStatus(OrderStatus targetStatus)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);

        // Necessário para o consumo de reservas no pagamento aprovado.
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var transitions = targetStatus switch
        {
            OrderStatus.Created => Array.Empty<Action<Order>>(),
            OrderStatus.AwaitingPayment => new Action<Order>[] { o => o.MarkAsAwaitingPayment() },
            OrderStatus.Paid => new Action<Order>[] { o => o.MarkAsAwaitingPayment(), o => o.MarkAsPaid() },
            OrderStatus.Canceled => new Action<Order>[] { o => o.Cancel() },
            _ => throw new ArgumentOutOfRangeException(nameof(targetStatus))
        };
        foreach (var t in transitions) t(order);
        return order;
    }

    // Reserva ativa para o pedido — pré-condição do caminho feliz de aprovação
    // (ADR-034): sem reserva ativa, a aprovação é tratada como tardia.
    private void SetupActiveReservationFor(Order order)
    {
        var reservations = order.Items.Select(i => new InventoryReservation(
            i.ProductId, order.Id, order.CustomerId, i.Quantity,
            ApplicationTestHost.FixedUtcNow, ApplicationTestHost.FixedUtcNow.AddMinutes(15))).ToList();
        _host.Reservations.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<InventoryReservation>)reservations);
    }

    [Fact]
    public async Task CreatePayment_OrderNotFound_Throws()
    {
        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreatePaymentCommand(Guid.NewGuid(), "PIX"), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreatePayment_OrderAlreadyPaid_ThrowsValidation()
    {
        var order = BuildOrderInStatus(OrderStatus.Paid);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreatePaymentCommand(order.Id, "PIX"), default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*Paid*");

        _host.Payments.DidNotReceive().Add(Arg.Any<Payment>());
    }

    [Fact]
    public async Task CreatePayment_FromCreatedStatus_MarksAsAwaitingAndPersistsPayment()
    {
        var order = BuildOrderInStatus(OrderStatus.Created);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        var paymentId = await handler.HandleAsync(new CreatePaymentCommand(order.Id, "PIX"), default);

        paymentId.Should().NotBeEmpty();
        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        _host.Payments.Received(1).Add(Arg.Is<Payment>(p =>
            p.OrderId == order.Id &&
            p.Method == "PIX" &&
            p.Amount.Amount == order.Total.Amount));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SimulateApproval_HappyPath_ApprovesPaymentAndMarksOrderPaid()
    {
        var order = BuildOrderInStatus(OrderStatus.AwaitingPayment);
        SetupActiveReservationFor(order);
        var payment = new Payment(order.Id, order.Total, "PIX", ApplicationTestHost.FixedUtcNow);
        _host.Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<SimulatePaymentApprovalCommand>();
        await handler.HandleAsync(new SimulatePaymentApprovalCommand(payment.Id), default);

        payment.Status.Should().Be(PaymentStatus.Approved);
        order.Status.Should().Be(OrderStatus.Paid);
        _host.Payments.Received(1).Update(payment);
        _host.Orders.Received(1).Update(order);
        // Caminho feliz agora salva a aprovação e a criação de frete (transações separadas).
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SimulateApproval_PaymentNotFound_Throws()
    {
        var handler = _host.CommandHandler<SimulatePaymentApprovalCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new SimulatePaymentApprovalCommand(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task SimulateRefusal_HappyPath_RefusesAndPersists()
    {
        var order = BuildOrderInStatus(OrderStatus.AwaitingPayment);
        var payment = new Payment(order.Id, order.Total, "PIX", ApplicationTestHost.FixedUtcNow);
        _host.Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.CommandHandler<SimulatePaymentRefusalCommand>();
        await handler.HandleAsync(new SimulatePaymentRefusalCommand(payment.Id, "saldo insuficiente"), default);

        payment.Status.Should().Be(PaymentStatus.Refused);
        payment.RefusalReason.Should().Be("saldo insuficiente");
        _host.Payments.Received(1).Update(payment);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // BUGFIX SPRINT — bug 6: pagamento aprovado deve transicionar o pedido para Paid
    // sem depender de um segundo round-trip do frontend.
    [Fact]
    public async Task CreatePayment_CreditCardApproved_MarksOrderAsPaid()
    {
        var order = BuildOrderInStatus(OrderStatus.Created);
        SetupActiveReservationFor(order);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Vault
            .ChargeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Store.Application.Abstractions.Services.VaultChargeResult(true, null));

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        await handler.HandleAsync(
            new CreatePaymentCommand(
                order.Id,
                "CreditCard",
                CardData: new CreditCardData("Ana", "4111111111111111", 12, DateTime.UtcNow.Year + 1),
                Cvv: "123"),
            default);

        // Cartão aprovado passa pelo fluxo unificado: pedido pago + reserva consumida.
        order.Status.Should().Be(OrderStatus.Paid);
        _host.Payments.Received(1).Add(Arg.Any<Payment>());
        await _host.UnitOfWork.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // BUGFIX SPRINT — bug 6: pagamento recusado mantém o pedido em AwaitingPayment.
    [Fact]
    public async Task CreatePayment_CreditCardRefused_KeepsOrderAwaitingPayment()
    {
        var order = BuildOrderInStatus(OrderStatus.Created);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Vault
            .ChargeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Store.Application.Abstractions.Services.VaultChargeResult(false, "saldo insuficiente"));

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        await handler.HandleAsync(
            new CreatePaymentCommand(
                order.Id,
                "CreditCard",
                CardData: new CreditCardData("Ana", "4111111111111111", 12, DateTime.UtcNow.Year + 1),
                Cvv: "123"),
            default);

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        _host.Payments.Received(1).Add(Arg.Is<Payment>(p => p.Status == PaymentStatus.Refused));
    }

    // BUGFIX SPRINT — bug 6: para métodos não-cartão, o pagamento fica Pending e
    // o pedido vai apenas para AwaitingPayment. A transição para Paid acontece
    // depois, em SimulatePaymentApproval.
    [Fact]
    public async Task CreatePayment_PixPendingPath_LeavesOrderAwaitingPayment()
    {
        var order = BuildOrderInStatus(OrderStatus.Created);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CreatePaymentCommand, Guid>();
        await handler.HandleAsync(new CreatePaymentCommand(order.Id, "PIX"), default);

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        _host.Payments.Received(1).Add(Arg.Is<Payment>(p => p.Status == PaymentStatus.Pending));
    }

    [Fact]
    public async Task GetPaymentById_NotFound_Throws()
    {
        var handler = _host.QueryHandler<GetPaymentByIdQuery, PaymentDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetPaymentByIdQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetPaymentById_HappyPath_ReturnsDto()
    {
        var order = BuildOrderInStatus(OrderStatus.AwaitingPayment);
        var payment = new Payment(order.Id, order.Total, "PIX", ApplicationTestHost.FixedUtcNow);
        _host.Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = _host.QueryHandler<GetPaymentByIdQuery, PaymentDto>();
        var dto = await handler.HandleAsync(new GetPaymentByIdQuery(payment.Id), default);

        dto.Id.Should().Be(payment.Id);
        dto.Method.Should().Be("PIX");
    }

}
