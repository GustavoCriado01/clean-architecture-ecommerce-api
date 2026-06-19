using FluentValidation.TestHelper;
using Store.Application.Customers.Commands;
using Store.Application.Customers.Queries;

namespace Store.UnitTests.Application.Customers;

public sealed class CustomerValidatorTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateCustomer_Valid_Passes()
    {
        var validator = _host.Validator<CreateCustomerCommand>();
        var cmd = new CreateCustomerCommand("Ana Silva", "ana@example.com", "11999999999");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task CreateCustomer_ShortName_Fails()
    {
        var validator = _host.Validator<CreateCustomerCommand>();
        var cmd = new CreateCustomerCommand("Jo", "jo@example.com", "11999999999");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public async Task CreateCustomer_InvalidEmail_Fails()
    {
        var validator = _host.Validator<CreateCustomerCommand>();
        var cmd = new CreateCustomerCommand("Ana Silva", "nao-eh-email", "11999999999");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Fact]
    public async Task UpdateCustomer_EmptyId_Fails()
    {
        var validator = _host.Validator<UpdateCustomerCommand>();
        var cmd = new UpdateCustomerCommand(Guid.Empty, "Ana", "ana@example.com", "11999999999");

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.CustomerId);
    }

    [Fact]
    public async Task AddCustomerAddress_Valid_Passes()
    {
        var validator = _host.Validator<AddCustomerAddressCommand>();
        var cmd = new AddCustomerAddressCommand(
            Guid.NewGuid(), "Rua A", "100", null,
            "Centro", "São Paulo", "SP", "01000-000", "Brasil", true);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task AddCustomerAddress_MissingStreet_Fails()
    {
        var validator = _host.Validator<AddCustomerAddressCommand>();
        var cmd = new AddCustomerAddressCommand(
            Guid.NewGuid(), "", "100", null,
            "Centro", "São Paulo", "SP", "01000-000", "Brasil", true);

        var result = await validator.TestValidateAsync(cmd);

        result.ShouldHaveValidationErrorFor(x => x.Street);
    }

    [Fact]
    public async Task FindAddressByZipCode_Empty_Fails()
    {
        var validator = _host.Validator<FindAddressByZipCodeQuery>();
        var query = new FindAddressByZipCodeQuery("");

        var result = await validator.TestValidateAsync(query);

        result.ShouldHaveValidationErrorFor(x => x.ZipCode);
    }
}
