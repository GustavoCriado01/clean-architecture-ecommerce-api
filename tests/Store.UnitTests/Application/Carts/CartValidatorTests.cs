using FluentValidation.TestHelper;
using Store.Application.Carts.Commands;

namespace Store.UnitTests.Application.Carts;

public sealed class CartValidatorTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateCart_EmptyCustomer_Fails()
    {
        var validator = _host.Validator<CreateCartCommand>();
        var result = await validator.TestValidateAsync(new CreateCartCommand(Guid.Empty));

        result.ShouldHaveValidationErrorFor(x => x.CustomerId);
    }

    [Fact]
    public async Task AddItemToCart_ZeroQuantity_Fails()
    {
        var validator = _host.Validator<AddItemToCartCommand>();
        var cmd = new AddItemToCartCommand(Guid.NewGuid(), Guid.NewGuid(), 0);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Quantity);
    }

    [Fact]
    public async Task AddItemToCart_NegativeQuantity_Fails()
    {
        var validator = _host.Validator<AddItemToCartCommand>();
        var cmd = new AddItemToCartCommand(Guid.NewGuid(), Guid.NewGuid(), -1);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Quantity);
    }

    [Fact]
    public async Task AddItemToCart_Valid_Passes()
    {
        var validator = _host.Validator<AddItemToCartCommand>();
        var cmd = new AddItemToCartCommand(Guid.NewGuid(), Guid.NewGuid(), 2);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task UpdateCartItemQuantity_Zero_Fails()
    {
        var validator = _host.Validator<UpdateCartItemQuantityCommand>();
        var cmd = new UpdateCartItemQuantityCommand(Guid.NewGuid(), Guid.NewGuid(), 0);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Quantity);
    }

    [Fact]
    public async Task RemoveCartItem_EmptyIds_Fails()
    {
        var validator = _host.Validator<RemoveCartItemCommand>();
        var cmd = new RemoveCartItemCommand(Guid.Empty, Guid.Empty);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.CartId);
        result.ShouldHaveValidationErrorFor(x => x.ProductId);
    }

    [Fact]
    public async Task ClearCart_EmptyId_Fails()
    {
        var validator = _host.Validator<ClearCartCommand>();
        var result = await validator.TestValidateAsync(new ClearCartCommand(Guid.Empty));

        result.ShouldHaveValidationErrorFor(x => x.CartId);
    }
}
