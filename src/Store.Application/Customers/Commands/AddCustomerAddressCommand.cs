using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Application.Customers.Commands;

public sealed record AddCustomerAddressCommand(
    Guid CustomerId,
    string Street,
    string Number,
    string? Complement,
    string Neighborhood,
    string City,
    string State,
    string ZipCode,
    string Country,
    bool IsPrimary) : ICommand<Guid>;

internal sealed class AddCustomerAddressCommandValidator : AbstractValidator<AddCustomerAddressCommand>
{
    public AddCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Street).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Number).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Complement).MaximumLength(100);
        RuleFor(x => x.Neighborhood).NotEmpty().MaximumLength(100);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ZipCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(50);
    }
}

internal sealed class AddCustomerAddressCommandHandler : ICommandHandler<AddCustomerAddressCommand, Guid>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AddCustomerAddressCommand> _validator;

    public AddCustomerAddressCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<AddCustomerAddressCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(AddCustomerAddressCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var address = new Address(
            command.Street,
            command.Number,
            command.Complement,
            command.Neighborhood,
            command.City,
            command.State,
            command.ZipCode,
            command.Country);

        var addressId = customer.AddAddress(address, command.IsPrimary);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return addressId;
    }
}
