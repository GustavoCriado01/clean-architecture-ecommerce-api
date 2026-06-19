using FluentValidation.TestHelper;
using Store.Application.Payments.Commands;

namespace Store.UnitTests.Application.Payments;

public sealed class PaymentValidatorTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreatePayment_Valid_Passes()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(Guid.NewGuid(), "PIX"));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreatePayment_EmptyMethod_Fails()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(Guid.NewGuid(), ""));

        result.ShouldHaveValidationErrorFor(x => x.Method);
    }

    [Theory]
    [InlineData("Pix")]
    [InlineData("Boleto")]
    [InlineData("PayPal")]
    [InlineData("PicPay")]
    [InlineData("PIX")] // case-insensitive
    public async Task CreatePayment_NonCardMethod_Passes(string method)
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(Guid.NewGuid(), method));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreatePayment_CreditCard_WithoutCardData_Fails()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(Guid.NewGuid(), "CreditCard"));

        result.ShouldHaveAnyValidationError();
    }

    [Fact]
    public async Task CreatePayment_CreditCard_WithSavedMethodIdAndCvv_Passes()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(
            Guid.NewGuid(),
            "CreditCard",
            SavedPaymentMethodId: Guid.NewGuid(),
            Cvv: "123"));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreatePayment_CreditCard_WithCardDataAndCvv_Passes()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(
            Guid.NewGuid(),
            "CreditCard",
            CardData: new CreditCardData("Cliente Teste", "4111111111111111", 12, 2030),
            Cvv: "123"));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreatePayment_CreditCard_WithBothSavedAndCardData_Fails()
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(
            Guid.NewGuid(),
            "CreditCard",
            SavedPaymentMethodId: Guid.NewGuid(),
            CardData: new CreditCardData("X", "4111111111111111", 12, 2030),
            Cvv: "123"));

        result.ShouldHaveAnyValidationError();
    }

    [Fact]
    public async Task CreatePayment_NonCardMethod_WithSavedMethodId_Fails()
    {
        // anti-regresso: Pix/Boleto/PayPal/PicPay não aceitam SavedPaymentMethodId.
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(
            Guid.NewGuid(),
            "Pix",
            SavedPaymentMethodId: Guid.NewGuid()));

        result.ShouldHaveValidationErrorFor(x => x.SavedPaymentMethodId);
    }

    [Theory]
    [InlineData("Crypto")]
    [InlineData("Bitcoin")]
    [InlineData("Cash")]
    [InlineData("debito")]
    public async Task CreatePayment_UnknownMethod_Fails(string method)
    {
        var validator = _host.Validator<CreatePaymentCommand>();
        var result = await validator.TestValidateAsync(new CreatePaymentCommand(Guid.NewGuid(), method));

        result.ShouldHaveValidationErrorFor(x => x.Method);
    }

    [Fact]
    public async Task SimulateApproval_EmptyPaymentId_Fails()
    {
        var validator = _host.Validator<SimulatePaymentApprovalCommand>();
        var result = await validator.TestValidateAsync(new SimulatePaymentApprovalCommand(Guid.Empty));

        result.ShouldHaveValidationErrorFor(x => x.PaymentId);
    }

    [Fact]
    public async Task SimulateRefusal_EmptyReason_Fails()
    {
        var validator = _host.Validator<SimulatePaymentRefusalCommand>();
        var result = await validator.TestValidateAsync(new SimulatePaymentRefusalCommand(Guid.NewGuid(), ""));

        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }
}
