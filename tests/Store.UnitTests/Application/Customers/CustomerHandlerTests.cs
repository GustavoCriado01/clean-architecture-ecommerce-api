using FluentValidation;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Customers.Commands;
using Store.Application.Customers.Dtos;
using Store.Application.Customers.Queries;
using Store.Domain.Customers;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Customers;

public sealed class CustomerHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task CreateCustomer_DuplicateEmail_ThrowsValidationException()
    {
        _host.Customers.ExistsByEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<CreateCustomerCommand, Guid>();
        var cmd = new CreateCustomerCommand("Ana Silva", "ana@example.com", "11999999999");

        await FluentActions.Awaiting(() => handler.HandleAsync(cmd, default))
            .Should().ThrowAsync<ValidationException>().WithMessage("*ana@example.com*");

        _host.Customers.DidNotReceive().Add(Arg.Any<Customer>());
        await _host.UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCustomer_HappyPath_AddsAndSaves()
    {
        _host.Customers.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var handler = _host.CommandHandler<CreateCustomerCommand, Guid>();
        var id = await handler.HandleAsync(new CreateCustomerCommand("Ana Silva", "ana@example.com", "11999999999"), default);

        id.Should().NotBeEmpty();
        _host.Customers.Received(1).Add(Arg.Is<Customer>(c => c.Email.Value == "ana@example.com"));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateCustomer_InvalidEmail_ValidatorFails()
    {
        var handler = _host.CommandHandler<CreateCustomerCommand, Guid>();

        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new CreateCustomerCommand("Ana Silva", "nao-eh-email", "11999999999"), default))
            .Should().ThrowAsync<ValidationException>();

        _host.Customers.DidNotReceive().Add(Arg.Any<Customer>());
    }

    [Fact]
    public async Task UpdateCustomer_DuplicateEmail_Throws()
    {
        var customer = TestFactories.SampleCustomer(email: "old@example.com");
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);
        _host.Customers.ExistsByEmailAsync("new@example.com", Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<UpdateCustomerCommand>();

        await FluentActions.Awaiting(() =>
                handler.HandleAsync(new UpdateCustomerCommand(customer.Id, "Ana", "new@example.com", "11999999999"), default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task UpdateCustomer_SameEmail_DoesNotCheckUniqueness()
    {
        var customer = TestFactories.SampleCustomer(email: "ana@example.com");
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<UpdateCustomerCommand>();
        await handler.HandleAsync(new UpdateCustomerCommand(customer.Id, "Ana Maria", "ana@example.com", "11999999999"), default);

        await _host.Customers.DidNotReceive().ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        customer.Name.Should().Be("Ana Maria");
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddCustomerAddress_HappyPath_ReturnsAddressId()
    {
        var customer = TestFactories.SampleCustomer();
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<AddCustomerAddressCommand, Guid>();
        var addressId = await handler.HandleAsync(
            new AddCustomerAddressCommand(customer.Id,
                "Rua A", "100", null, "Centro", "São Paulo", "SP", "01000-000", "Brasil", true),
            default);

        addressId.Should().NotBeEmpty();
        customer.Addresses.Should().ContainSingle(a => a.Id == addressId && a.IsPrimary);
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddCustomerAddress_CustomerNotFound_Throws()
    {
        var handler = _host.CommandHandler<AddCustomerAddressCommand, Guid>();
        await FluentActions.Awaiting(() => handler.HandleAsync(
                new AddCustomerAddressCommand(Guid.NewGuid(),
                    "Rua A", "100", null, "Centro", "São Paulo", "SP", "01000-000", "Brasil", false),
                default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task SetMainAddress_HappyPath_MarksAsPrimary()
    {
        var customer = TestFactories.SampleCustomer();
        var addressIdA = customer.AddAddress(TestFactories.SampleAddress(), isPrimary: true);
        var addressIdB = customer.AddAddress(TestFactories.SampleAddress(), isPrimary: false);
        _host.Customers.GetByIdAsync(customer.Id, Arg.Any<CancellationToken>()).Returns(customer);

        var handler = _host.CommandHandler<SetMainAddressCommand>();
        await handler.HandleAsync(new SetMainAddressCommand(customer.Id, addressIdB), default);

        customer.Addresses.Single(a => a.Id == addressIdA).IsPrimary.Should().BeFalse();
        customer.Addresses.Single(a => a.Id == addressIdB).IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task GetCustomerById_NotFound_Throws()
    {
        var handler = _host.QueryHandler<GetCustomerByIdQuery, CustomerDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetCustomerByIdQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task FindAddressByZipCode_NotFound_Throws()
    {
        _host.ZipCode.LookupAsync("00000-000", Arg.Any<CancellationToken>())
            .Returns((ZipCodeLookupResult?)null);

        var handler = _host.QueryHandler<FindAddressByZipCodeQuery, AddressDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new FindAddressByZipCodeQuery("00000-000"), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task FindAddressByZipCode_HappyPath_ReturnsDtoFromLookup()
    {
        _host.ZipCode.LookupAsync("01000-000", Arg.Any<CancellationToken>())
            .Returns(new ZipCodeLookupResult("01000-000", "Av. Paulista", "Bela Vista", "São Paulo", "SP", "Brasil"));

        var handler = _host.QueryHandler<FindAddressByZipCodeQuery, AddressDto>();
        var dto = await handler.HandleAsync(new FindAddressByZipCodeQuery("01000-000"), default);

        dto.Street.Should().Be("Av. Paulista");
        dto.City.Should().Be("São Paulo");
        dto.ZipCode.Should().Be("01000-000");
        dto.Number.Should().BeEmpty();
    }
}
