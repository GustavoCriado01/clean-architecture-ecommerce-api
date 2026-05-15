using Store.Application.Carts.Commands;
using Store.Application.Carts.Dtos;
using Store.Application.Carts.Queries;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Customers;
using Store.Domain.Exceptions;
using Store.Domain.Products;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Carts;

public sealed class CartHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateCart_CustomerNotFound_Throws()
    {
        var handler = _host.CommandHandler<CreateCartCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new CreateCartCommand(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateCart_ExistingCart_ReturnsExistingId()
    {
        var customer = TestFactories.SampleCustomer();
        var existingCart = new Cart(customer.Id);
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(existingCart);

        var handler = _host.CommandHandler<CreateCartCommand, Guid>();
        var id = await handler.HandleAsync(new CreateCartCommand(customer.Id), default);

        id.Should().Be(existingCart.Id);
        _host.Carts.DidNotReceive().Add(Arg.Any<Cart>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCart_NoExistingCart_AddsAndSaves()
    {
        var customer = TestFactories.SampleCustomer();
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns((Cart?)null);

        var handler = _host.CommandHandler<CreateCartCommand, Guid>();
        var id = await handler.HandleAsync(new CreateCartCommand(customer.Id), default);

        id.Should().NotBeEmpty();
        _host.Carts.Received(1).Add(Arg.Is<Cart>(c => c.CustomerId == customer.Id));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddItemToCart_CartNotFound_Throws()
    {
        var handler = _host.CommandHandler<AddItemToCartCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new AddItemToCartCommand(Guid.NewGuid(), Guid.NewGuid(), 1), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AddItemToCart_ProductNotFound_Throws()
    {
        var cart = new Cart(Guid.NewGuid());
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<AddItemToCartCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new AddItemToCartCommand(cart.Id, Guid.NewGuid(), 1), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AddItemToCart_InsufficientStock_ThrowsDomainError()
    {
        var cart = new Cart(Guid.NewGuid());
        var product = TestFactories.SampleProduct(stock: 1);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<AddItemToCartCommand>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new AddItemToCartCommand(cart.Id, product.Id, 5), default))
            .Should().ThrowAsync<InsufficientStockException>();

        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddItemToCart_HappyPath_UpdatesCartAndSaves()
    {
        var cart = new Cart(Guid.NewGuid());
        var product = TestFactories.SampleProduct(price: 25m, stock: 10);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<AddItemToCartCommand>();
        await handler.HandleAsync(new AddItemToCartCommand(cart.Id, product.Id, 2), default);

        cart.Items.Should().ContainSingle(i => i.ProductId == product.Id && i.Quantity == 2);
        cart.Total.Amount.Should().Be(50m);
        _host.Carts.Received(1).Update(cart);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCartItemQuantity_ChangesQty()
    {
        var cart = new Cart(Guid.NewGuid());
        var product = TestFactories.SampleProduct(price: 10m, stock: 10);
        cart.AddItem(product, 2);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<UpdateCartItemQuantityCommand>();
        await handler.HandleAsync(new UpdateCartItemQuantityCommand(cart.Id, product.Id, 4), default);

        cart.Items.Single().Quantity.Should().Be(4);
        cart.Total.Amount.Should().Be(40m);
    }

    [Fact]
    public async Task RemoveCartItem_HappyPath_Removes()
    {
        var cart = new Cart(Guid.NewGuid());
        var product = TestFactories.SampleProduct(stock: 10);
        cart.AddItem(product, 1);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<RemoveCartItemCommand>();
        await handler.HandleAsync(new RemoveCartItemCommand(cart.Id, product.Id), default);

        cart.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ClearCart_HappyPath_RemovesAll()
    {
        var cart = new Cart(Guid.NewGuid());
        cart.AddItem(TestFactories.SampleProduct(sku: "A-001", stock: 5), 1);
        cart.AddItem(TestFactories.SampleProduct(sku: "B-001", stock: 5), 1);
        _host.Carts.GetByIdAsync(cart.Id, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<ClearCartCommand>();
        await handler.HandleAsync(new ClearCartCommand(cart.Id), default);

        cart.Items.Should().BeEmpty();
        _host.Carts.Received(1).Update(cart);
    }

    [Fact]
    public async Task GetCart_NotFound_Throws()
    {
        var handler = _host.QueryHandler<GetCartQuery, CartDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetCartQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }
}
