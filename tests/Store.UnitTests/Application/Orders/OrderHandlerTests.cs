using FluentValidation;
using Store.Application.Common;
using Store.Application.Orders.Commands;
using Store.Application.Orders.Dtos;
using Store.Application.Orders.Queries;
using Store.Domain.Carts;
using Store.Domain.Coupons;
using Store.Domain.Customers;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Orders;

public sealed class OrderHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    private (Customer customer, Cart cart, Guid addressId, Store.Domain.Products.Product product) SeedHappyCartScenario(int qty = 2, decimal price = 50m)
    {
        var customer = TestFactories.SampleCustomer();
        var addressId = customer.AddAddress(TestFactories.SampleAddress(), isPrimary: true);
        var product = TestFactories.SampleProduct(price: price, stock: 10);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, qty);

        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        _host.Shipping.CalculateAsync(Arg.Any<Address>(), Arg.Any<IReadOnlyCollection<Store.Application.Abstractions.Services.ShippingItem>>(), Arg.Any<CancellationToken>())
            .Returns(new Store.Application.Abstractions.Services.ShippingCalculation(new Money(10m), 7));

        return (customer, cart, addressId, product);
    }

    [Fact]
    public async Task CreateOrderFromCart_CartNotFound_Throws()
    {
        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreateOrderFromCartCommand(Guid.NewGuid(), Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateOrderFromCart_EmptyCart_ThrowsValidation()
    {
        var customer = TestFactories.SampleCustomer();
        var cart = new Cart(customer.Id);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreateOrderFromCartCommand(cart.Id, Guid.NewGuid()), default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*Carrinho vazio*");
    }

    [Fact]
    public async Task CreateOrderFromCart_ShippingAddressNotInCustomer_Throws()
    {
        var (_, cart, _, _) = SeedHappyCartScenario();

        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreateOrderFromCartCommand(cart.Id, Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateOrderFromCart_CouponCodeNotFound_Throws()
    {
        var (_, cart, addressId, _) = SeedHappyCartScenario();
        _host.Coupons.GetByCodeAsync("FAKE", Arg.Any<CancellationToken>()).Returns((Coupon?)null);

        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CreateOrderFromCartCommand(cart.Id, addressId, "FAKE"), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateOrderFromCart_HappyPath_PersistsOrderAndClearsCart()
    {
        var (_, cart, addressId, product) = SeedHappyCartScenario(qty: 2, price: 50m);

        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        var orderId = await handler.HandleAsync(new CreateOrderFromCartCommand(cart.Id, addressId), default);

        orderId.Should().NotBeEmpty();
        cart.Items.Should().BeEmpty();
        // RESERVA DE ESTOQUE: o físico NÃO cai na criação do pedido — cria-se
        // uma reserva ativa; o físico só cai no consumo (pagamento aprovado).
        product.Stock.Should().Be(10);
        _host.Reservations.Received(1).Add(Arg.Is<Store.Domain.Inventory.InventoryReservation>(r =>
            r.ProductId == product.Id && r.Quantity == 2 && r.IsActive));
        _host.Orders.Received(1).Add(Arg.Is<Order>(o =>
            o.Subtotal.Amount == 100m &&
            o.ShippingCost.Amount == 10m &&
            o.Total.Amount == 110m));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateOrderFromCart_WithCoupon_AppliesDiscountAndIncrementsUses()
    {
        var (_, cart, addressId, _) = SeedHappyCartScenario(qty: 2, price: 100m);
        var coupon = TestFactories.PercentageCoupon("PROMO10", 10m);
        _host.Coupons.GetByCodeAsync("PROMO10", Arg.Any<CancellationToken>()).Returns(coupon);

        var handler = _host.CommandHandler<CreateOrderFromCartCommand, Guid>();
        await handler.HandleAsync(new CreateOrderFromCartCommand(cart.Id, addressId, "promo10"), default);

        coupon.CurrentUses.Should().Be(1);
        _host.Orders.Received(1).Add(Arg.Is<Order>(o =>
            o.CouponCode == "PROMO10" &&
            o.Discount.Amount == 20m &&
            o.Total.Amount == 190m));
        _host.Coupons.Received(1).Update(coupon);
    }

    [Fact]
    public async Task CancelOrder_HappyPath_CallsCancelAndSaves()
    {
        var customer = TestFactories.SampleCustomer();
        var addressId = customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(new CancelOrderCommand(order.Id, "cliente desistiu"), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // address id é só para satisfazer o método de teste
        _ = addressId;
    }

    // ADR-044 — cancelamento administrativo exige motivo + confirmação (número do pedido).

    [Fact]
    public async Task CancelOrder_Administrative_WithoutReason_FailsValidation()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-ADM-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new CancelOrderCommand(order.Id, Reason: null, ConfirmationText: order.OrderNumber, IsAdministrative: true), default))
            .Should().ThrowAsync<FluentValidation.ValidationException>();

        order.Status.Should().NotBe(OrderStatus.Canceled);
    }

    [Fact]
    public async Task CancelOrder_Administrative_WrongConfirmation_Throws()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-ADM-2", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        var act = () => handler.HandleAsync(
            new CancelOrderCommand(order.Id, Reason: "fraude", ConfirmationText: "ERRADO", IsAdministrative: true), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.ConfirmationRequired);
        order.Status.Should().NotBe(OrderStatus.Canceled);
    }

    [Fact]
    public async Task CancelOrder_Administrative_WithReasonAndConfirmation_Succeeds()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-ADM-3", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<CancelOrderCommand>();
        await handler.HandleAsync(
            new CancelOrderCommand(order.Id, Reason: "fraude confirmada", ConfirmationText: order.OrderNumber, IsAdministrative: true),
            default);

        order.Status.Should().Be(OrderStatus.Canceled);
    }

    [Fact]
    public async Task ChangeOrderStatus_ToPaid_WithApprovedPayment_Succeeds()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-2", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        var approvedPayment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        approvedPayment.Approve(ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments
            .GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns(approvedPayment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.Paid), default);

        order.Status.Should().Be(OrderStatus.Paid);
    }

    [Fact]
    public async Task ChangeOrderStatus_ToPaid_WithoutApprovedPayment_Throws()
    {
        // Phase 14 fix: admin couldn't flip Paid while payment was still Pending.
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-PAID-NEG", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        var pendingPayment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments
            .GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns(pendingPayment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ChangeOrderStatusCommand(order.Id, OrderStatus.Paid), default))
            .Should().ThrowAsync<BusinessRuleException>()
            .WithMessage("*pagamento*antes de alterar*");

        order.Status.Should().Be(OrderStatus.AwaitingPayment);
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeOrderStatus_ToCreated_ThrowsValidation()
    {
        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        var order = SeedExistingOrder("ORD-X");

        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ChangeOrderStatusCommand(order.Id, OrderStatus.Created), default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*Created*");
    }

    [Fact]
    public async Task ChangeOrderStatus_ToPreparing_WithoutApprovedPayment_Throws()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-PREP-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments
            .GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns((Store.Domain.Payments.Payment?)null);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ChangeOrderStatusCommand(order.Id, OrderStatus.Preparing), default))
            .Should().ThrowAsync<BusinessRuleException>()
            .WithMessage("*pagamento*antes de alterar*");

        order.Status.Should().Be(OrderStatus.Paid);
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeOrderStatus_ToShipped_WithoutApprovedPayment_Throws()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-SHIP-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        order.StartPreparing();
        var pendingPayment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments
            .GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns(pendingPayment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ChangeOrderStatusCommand(order.Id, OrderStatus.Shipped), default))
            .Should().ThrowAsync<BusinessRuleException>();

        order.Status.Should().Be(OrderStatus.Preparing);
    }

    [Fact]
    public async Task ChangeOrderStatus_ToPreparing_WithApprovedPayment_Succeeds()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-PREP-OK", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        var approvedPayment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        approvedPayment.Approve(ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments
            .GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns(approvedPayment);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.Preparing), default);

        order.Status.Should().Be(OrderStatus.Preparing);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Order AwaitingInvoiceOrderWithApprovedPayment(string number)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create(number, customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        order.StartPreparing();
        order.MarkAsAwaitingInvoice();
        var approvedPayment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        approvedPayment.Approve(ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(approvedPayment);
        return order;
    }

    [Fact]
    public async Task ChangeOrderStatus_ToInvoiceIssued_WithoutValidInvoice_Throws()
    {
        var order = AwaitingInvoiceOrderWithApprovedPayment("ORD-NF-NEG");
        _host.Invoices.HasValidInvoiceAsync(order.Id, Arg.Any<CancellationToken>()).Returns(false);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new ChangeOrderStatusCommand(order.Id, OrderStatus.InvoiceIssued), default))
            .Should().ThrowAsync<BusinessRuleException>()
            .WithMessage("*nota fiscal válida*");

        order.Status.Should().Be(OrderStatus.AwaitingInvoice);
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeOrderStatus_ToInvoiceIssued_WithValidInvoice_Succeeds()
    {
        var order = AwaitingInvoiceOrderWithApprovedPayment("ORD-NF-OK");
        _host.Invoices.HasValidInvoiceAsync(order.Id, Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.InvoiceIssued), default);

        order.Status.Should().Be(OrderStatus.InvoiceIssued);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- RefundOrderCommand (Phase 13) -----------------------------------

    [Fact]
    public async Task RefundOrder_PaidWithRestock_IncreasesStockAndRefunds()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-REF-1", customer, customer.Addresses.Single().Address,
            new[] { (product, 2) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        product.DecreaseStock(2); // simula o consumo da reserva no pagamento

        // RESERVA DE ESTOQUE: reserva consumida do pedido — o refund (pré-envio)
        // devolve o estoque físico com base nas reservas Consumed.
        var reservation = new Store.Domain.Inventory.InventoryReservation(
            product.Id, order.Id, customer.Id, 2, ApplicationTestHost.FixedUtcNow,
            ApplicationTestHost.FixedUtcNow.AddMinutes(15));
        reservation.Consume(ApplicationTestHost.FixedUtcNow);
        _host.Reservations.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Store.Domain.Inventory.InventoryReservation>)new List<Store.Domain.Inventory.InventoryReservation> { reservation });

        var payment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        payment.Approve(ApplicationTestHost.FixedUtcNow);

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var stockBefore = product.Stock;
        var handler = _host.CommandHandler<RefundOrderCommand>();
        await handler.HandleAsync(new RefundOrderCommand(order.Id, RestockItems: true, "cliente desistiu", order.OrderNumber), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(Store.Domain.Payments.PaymentStatus.Refunded);
        product.Stock.Should().Be(stockBefore + 2);
    }

    [Fact]
    public async Task RefundOrder_NoConsumedReservation_DoesNotChangeStock()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-REF-2", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();

        // Sem reservas Consumed registradas para o pedido → nada a reabastecer.
        var payment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        payment.Approve(ApplicationTestHost.FixedUtcNow);

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var stockBefore = product.Stock;
        var handler = _host.CommandHandler<RefundOrderCommand>();
        await handler.HandleAsync(new RefundOrderCommand(order.Id, RestockItems: false, "ajuste manual", order.OrderNumber), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(Store.Domain.Payments.PaymentStatus.Refunded);
        product.Stock.Should().Be(stockBefore);
    }

    [Theory]
    [InlineData(OrderStatus.Shipped)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Canceled)]
    public async Task RefundOrder_BlockedStatuses_Throws(OrderStatus blockedStatus)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-BLK", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);

        if (blockedStatus == OrderStatus.Canceled)
        {
            order.Cancel();
        }
        else
        {
            order.MarkAsAwaitingPayment();
            order.MarkAsPaid();
            order.StartPreparing();
            order.Ship();
            if (blockedStatus == OrderStatus.Delivered) order.MarkAsDelivered();
        }

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new RefundOrderCommand(order.Id, false, "ajuste", order.OrderNumber), default))
            .Should().ThrowAsync<BusinessRuleException>()
            .WithMessage("*enviados*reembolsados*");

        order.Status.Should().Be(blockedStatus);
    }

    // BUGFIX SPRINT — refund é idempotente: segunda chamada sobre o mesmo
    // pedido (já Canceled + Payment Refunded) falha de forma controlada e
    // NÃO emite um segundo update no pagamento.
    [Fact]
    public async Task RefundOrder_CalledTwice_DoesNotDoubleRefund()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-IDEM", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        product.DecreaseStock(1);

        var payment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        payment.Approve(ApplicationTestHost.FixedUtcNow);

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        await handler.HandleAsync(new RefundOrderCommand(order.Id, RestockItems: false, "estorno", order.OrderNumber), default);

        order.Status.Should().Be(OrderStatus.Canceled);
        payment.Status.Should().Be(Store.Domain.Payments.PaymentStatus.Refunded);
        _host.Payments.Received(1).Update(payment);

        // Segunda chamada: o pré-check do RefundOrderCommandHandler bloqueia
        // (order já está Canceled) com mensagem amigável.
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new RefundOrderCommand(order.Id, RestockItems: false, "estorno", order.OrderNumber), default))
            .Should().ThrowAsync<BusinessRuleException>();

        _host.Payments.Received(1).Update(payment); // ainda 1, não 2
    }

    // BUGFIX SPRINT — garantia explícita: Order.Status nunca termina em Refunded.
    // Refunded é exclusivo de Payment.
    [Fact]
    public async Task RefundOrder_OrderNeverEndsInRefundedStatus()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-NEVR", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();
        product.DecreaseStock(1);

        var payment = new Store.Domain.Payments.Payment(order.Id, order.Total, "CreditCard", ApplicationTestHost.FixedUtcNow);
        payment.Approve(ApplicationTestHost.FixedUtcNow);

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(payment);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        await handler.HandleAsync(new RefundOrderCommand(order.Id, true, "estorno", order.OrderNumber), default);

        order.Status.Should().NotBe(OrderStatus.Refunded);
        order.Status.Should().Be(OrderStatus.Canceled);
    }

    [Fact]
    public async Task RefundOrder_NoApprovedPayment_Throws()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 5);
        var order = Order.Create("ORD-NP", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        order.MarkAsPaid();

        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Payments.GetByOrderIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns((Store.Domain.Payments.Payment?)null);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new RefundOrderCommand(order.Id, false, "estorno", order.OrderNumber), default))
            .Should().ThrowAsync<BusinessRuleException>()
            .WithMessage("*aprovados*reembolsados*");
    }

    // ADR-044 — estorno exige motivo (validação) e confirmação (número do pedido).
    [Fact]
    public async Task RefundOrder_WithoutReason_FailsValidation()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-RR", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new RefundOrderCommand(order.Id, false, Reason: null, ConfirmationText: order.OrderNumber), default))
            .Should().ThrowAsync<FluentValidation.ValidationException>();
    }

    [Fact]
    public async Task RefundOrder_WrongConfirmation_Throws()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-RC", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<RefundOrderCommand>();
        var act = () => handler.HandleAsync(
            new RefundOrderCommand(order.Id, false, Reason: "estorno", ConfirmationText: "NAO-BATE"), default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(BusinessRuleCodes.ConfirmationRequired);
    }

    private Order SeedExistingOrder(string orderNumber)
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create(orderNumber, customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    [Fact]
    public async Task ApplyCouponPreview_NoCoupon_ReturnsInvalid()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(price: 50m, stock: 5);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, 1);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Coupons.GetByCodeAsync("FAKE", Arg.Any<CancellationToken>()).Returns((Coupon?)null);

        var handler = _host.QueryHandler<ApplyCouponPreviewQuery, ApplyCouponPreviewDto>();
        var dto = await handler.HandleAsync(new ApplyCouponPreviewQuery(cart.Id, "FAKE"), default);

        dto.IsValid.Should().BeFalse();
        dto.InvalidReason.Should().Contain("não encontrado");
        dto.Total.Amount.Should().Be(50m);
        dto.Discount.Amount.Should().Be(0m);
    }

    [Fact]
    public async Task ApplyCouponPreview_ExpiredCoupon_ReturnsInvalidReason()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(price: 100m, stock: 5);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, 1);
        var expired = TestFactories.PercentageCoupon(
            "EXPIRED10", 10m, expiresAt: ApplicationTestHost.FixedUtcNow.AddDays(-1));
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Coupons.GetByCodeAsync("EXPIRED10", Arg.Any<CancellationToken>()).Returns(expired);

        var handler = _host.QueryHandler<ApplyCouponPreviewQuery, ApplyCouponPreviewDto>();
        var dto = await handler.HandleAsync(new ApplyCouponPreviewQuery(cart.Id, "EXPIRED10"), default);

        dto.IsValid.Should().BeFalse();
        dto.InvalidReason.Should().Contain("expirou");
    }

    [Fact]
    public async Task ApplyCouponPreview_ValidPercentage_ReturnsDiscountedTotal()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(price: 100m, stock: 5);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, 2);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Coupons.GetByCodeAsync("PROMO10", Arg.Any<CancellationToken>())
            .Returns(TestFactories.PercentageCoupon("PROMO10", 10m));

        var handler = _host.QueryHandler<ApplyCouponPreviewQuery, ApplyCouponPreviewDto>();
        var dto = await handler.HandleAsync(new ApplyCouponPreviewQuery(cart.Id, "promo10"), default);

        dto.IsValid.Should().BeTrue();
        dto.Subtotal.Amount.Should().Be(200m);
        dto.Discount.Amount.Should().Be(20m);
        dto.Total.Amount.Should().Be(180m);
    }

    [Fact]
    public async Task CalculateShipping_HappyPath_DelegatesToService()
    {
        var customer = TestFactories.SampleCustomer();
        var addressId = customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 5);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, 3);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Shipping.CalculateAsync(Arg.Any<Address>(), Arg.Any<IReadOnlyCollection<Store.Application.Abstractions.Services.ShippingItem>>(), Arg.Any<CancellationToken>())
            .Returns(new Store.Application.Abstractions.Services.ShippingCalculation(new Money(15m), 7));

        var handler = _host.QueryHandler<CalculateShippingQuery, ShippingQuoteDto>();
        var dto = await handler.HandleAsync(new CalculateShippingQuery(cart.Id, addressId), default);

        dto.Cost.Amount.Should().Be(15m);
        await _host.Shipping.Received(1).CalculateAsync(
            Arg.Any<Address>(),
            Arg.Is<IReadOnlyCollection<Store.Application.Abstractions.Services.ShippingItem>>(items =>
                items.Count == 1 && items.Single().Quantity == 3),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrderById_NotFound_Throws()
    {
        var handler = _host.QueryHandler<GetOrderByIdQuery, OrderDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetOrderByIdQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task ListCustomerOrders_DelegatesToRepo()
    {
        var customerId = Guid.NewGuid();
        _host.Orders.ListByCustomerAsync(customerId, Arg.Any<PaginationRequest>(), Arg.Any<CancellationToken>())
            .Returns(PagedResult<Order>.Empty(2, 10));

        var handler = _host.QueryHandler<ListCustomerOrdersQuery, PagedResult<OrderSummaryDto>>();
        var result = await handler.HandleAsync(new ListCustomerOrdersQuery(customerId, 2, 10), default);

        result.Page.Should().Be(2);
        result.PageSize.Should().Be(10);
        await _host.Orders.Received(1).ListByCustomerAsync(
            customerId,
            Arg.Is<PaginationRequest>(p => p.Page == 2 && p.PageSize == 10),
            Arg.Any<CancellationToken>());
    }
}
