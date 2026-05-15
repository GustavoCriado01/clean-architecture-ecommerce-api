using FluentValidation.TestHelper;
using Store.Application.Orders.Commands;
using Store.Application.Orders.Queries;
using Store.Domain.Orders;

namespace Store.UnitTests.Application.Orders;

public sealed class OrderValidatorTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateOrderFromCart_Valid_Passes()
    {
        var validator = _host.Validator<CreateOrderFromCartCommand>();
        var cmd = new CreateOrderFromCartCommand(Guid.NewGuid(), Guid.NewGuid(), "PROMO10");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreateOrderFromCart_EmptyCart_Fails()
    {
        var validator = _host.Validator<CreateOrderFromCartCommand>();
        var cmd = new CreateOrderFromCartCommand(Guid.Empty, Guid.NewGuid());

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.CartId);
    }

    [Fact]
    public async Task CreateOrderFromCart_EmptyShippingAddress_Fails()
    {
        var validator = _host.Validator<CreateOrderFromCartCommand>();
        var cmd = new CreateOrderFromCartCommand(Guid.NewGuid(), Guid.Empty);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.ShippingAddressId);
    }

    [Fact]
    public async Task ChangeOrderStatus_InvalidEnum_Fails()
    {
        var validator = _host.Validator<ChangeOrderStatusCommand>();
        var cmd = new ChangeOrderStatusCommand(Guid.NewGuid(), (OrderStatus)999);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.NewStatus);
    }

    [Fact]
    public async Task CancelOrder_EmptyId_Fails()
    {
        var validator = _host.Validator<CancelOrderCommand>();
        var result = await validator.TestValidateAsync(new CancelOrderCommand(Guid.Empty));

        result.ShouldHaveValidationErrorFor(x => x.OrderId);
    }

    [Fact]
    public async Task ApplyCouponPreview_EmptyCode_Fails()
    {
        var validator = _host.Validator<ApplyCouponPreviewQuery>();
        var result = await validator.TestValidateAsync(new ApplyCouponPreviewQuery(Guid.NewGuid(), ""));

        result.ShouldHaveValidationErrorFor(x => x.CouponCode);
    }

    [Fact]
    public async Task CalculateShipping_EmptyIds_Fails()
    {
        var validator = _host.Validator<CalculateShippingQuery>();
        var result = await validator.TestValidateAsync(new CalculateShippingQuery(Guid.Empty, Guid.Empty));

        result.ShouldHaveValidationErrorFor(x => x.CartId);
        result.ShouldHaveValidationErrorFor(x => x.ShippingAddressId);
    }
}
