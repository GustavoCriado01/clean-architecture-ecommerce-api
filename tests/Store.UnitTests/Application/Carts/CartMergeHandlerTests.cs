using Store.Application.Carts.Commands;
using Store.Application.Carts.Dtos;
using Store.Domain.Carts;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Carts;

public sealed class CartMergeHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Sync_UnionsKeepingMaxQuantity_AndIgnoresMissingProducts()
    {
        var customer = TestFactories.SampleCustomer();
        var backendProduct = TestFactories.SampleProduct(sku: "B-1", price: 10m, stock: 100);
        var localOnlyProduct = TestFactories.SampleProduct(sku: "C-1", price: 20m, stock: 100);
        var missing = Guid.NewGuid();

        var cart = new Cart(customer.Id);
        cart.AddItem(backendProduct, 3); // backend já tem B:3

        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Products.GetByIdAsync(backendProduct.Id, Arg.Any<CancellationToken>()).Returns(backendProduct);
        _host.Products.GetByIdAsync(localOnlyProduct.Id, Arg.Any<CancellationToken>()).Returns(localOnlyProduct);
        _host.Products.GetByIdAsync(missing, Arg.Any<CancellationToken>()).Returns((Store.Domain.Products.Product?)null);

        var handler = _host.CommandHandler<SyncCartCommand, CartDto>();
        var dto = await handler.HandleAsync(new SyncCartCommand(customer.Id, new[]
        {
            new CartItemInput(backendProduct.Id, 2), // local B:2 → max(3,2)=3
            new CartItemInput(localOnlyProduct.Id, 5), // novo C:5
            new CartItemInput(missing, 9), // ignorado
        }), default);

        cart.Items.Should().Contain(i => i.ProductId == backendProduct.Id && i.Quantity == 3);
        cart.Items.Should().Contain(i => i.ProductId == localOnlyProduct.Id && i.Quantity == 5);
        cart.Items.Should().HaveCount(2);
        dto.Items.Should().HaveCount(2);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sync_NoExistingCart_CreatesAndAdds()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(price: 10m, stock: 50);

        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns((Cart?)null);
        _host.Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);

        var handler = _host.CommandHandler<SyncCartCommand, CartDto>();
        var dto = await handler.HandleAsync(
            new SyncCartCommand(customer.Id, new[] { new CartItemInput(product.Id, 4) }), default);

        _host.Carts.Received(1).Add(Arg.Is<Cart>(c => c.CustomerId == customer.Id));
        dto.Items.Should().ContainSingle(i => i.ProductId == product.Id && i.Quantity == 4);
    }

    [Fact]
    public async Task Replace_ReplacesEntireCart()
    {
        var customer = TestFactories.SampleCustomer();
        var oldProduct = TestFactories.SampleProduct(sku: "OLD-1", stock: 10);
        var newProduct = TestFactories.SampleProduct(sku: "NEW-1", price: 15m, stock: 10);

        var cart = new Cart(customer.Id);
        cart.AddItem(oldProduct, 2);

        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(cart);
        _host.Products.GetByIdAsync(newProduct.Id, Arg.Any<CancellationToken>()).Returns(newProduct);

        var handler = _host.CommandHandler<ReplaceCartItemsCommand, CartDto>();
        await handler.HandleAsync(
            new ReplaceCartItemsCommand(customer.Id, new[] { new CartItemInput(newProduct.Id, 3) }), default);

        cart.Items.Should().ContainSingle(i => i.ProductId == newProduct.Id && i.Quantity == 3);
        cart.Items.Should().NotContain(i => i.ProductId == oldProduct.Id);
    }

    [Fact]
    public async Task Replace_EmptyItems_ClearsCart()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(stock: 10);
        var cart = new Cart(customer.Id);
        cart.AddItem(product, 2);

        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Carts.GetByCustomerIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(cart);

        var handler = _host.CommandHandler<ReplaceCartItemsCommand, CartDto>();
        var dto = await handler.HandleAsync(
            new ReplaceCartItemsCommand(customer.Id, Array.Empty<CartItemInput>()), default);

        cart.Items.Should().BeEmpty();
        dto.Items.Should().BeEmpty();
    }
}
