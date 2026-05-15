using FluentValidation;
using Store.Application.Common;
using Store.Application.Payments.Commands;
using Store.Application.Payments.Dtos;
using Store.Application.Payments.Queries;
using Store.Domain.Customers;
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
        var payment = new Payment(order.Id, order.Total, "PIX", ApplicationTestHost.FixedUtcNow);
        _host.Payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<SimulatePaymentApprovalCommand>();
        await handler.HandleAsync(new SimulatePaymentApprovalCommand(payment.Id), default);

        payment.Status.Should().Be(PaymentStatus.Approved);
        order.Status.Should().Be(OrderStatus.Paid);
        _host.Payments.Received(1).Update(payment);
        _host.Orders.Received(1).Update(order);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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
