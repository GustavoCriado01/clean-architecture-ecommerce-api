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
