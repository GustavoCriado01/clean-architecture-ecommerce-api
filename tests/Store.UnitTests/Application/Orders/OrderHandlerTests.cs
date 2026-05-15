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
            .Returns(new Money(10m));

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
        product.Stock.Should().Be(8);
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

    [Fact]
    public async Task ChangeOrderStatus_ToPaid_TransitionsAndSaves()
    {
        var customer = TestFactories.SampleCustomer();
        customer.AddAddress(TestFactories.SampleAddress(), true);
        var product = TestFactories.SampleProduct(stock: 10);
        var order = Order.Create("ORD-2", customer, customer.Addresses.Single().Address,
            new[] { (product, 1) }, new Money(5m), null, ApplicationTestHost.FixedUtcNow);
        order.MarkAsAwaitingPayment();
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var handler = _host.CommandHandler<ChangeOrderStatusCommand>();
        await handler.HandleAsync(new ChangeOrderStatusCommand(order.Id, OrderStatus.Paid), default);

        order.Status.Should().Be(OrderStatus.Paid);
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
            .Returns(new Money(15m));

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
