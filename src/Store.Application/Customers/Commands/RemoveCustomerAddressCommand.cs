using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Customers.Commands;

public sealed record RemoveCustomerAddressCommand(Guid CustomerId, Guid AddressId) : ICommand;

internal sealed class RemoveCustomerAddressCommandValidator : AbstractValidator<RemoveCustomerAddressCommand>
{
    public RemoveCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AddressId).NotEmpty();
    }
}

internal sealed class RemoveCustomerAddressCommandHandler : ICommandHandler<RemoveCustomerAddressCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RemoveCustomerAddressCommand> _validator;

    public RemoveCustomerAddressCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<RemoveCustomerAddressCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RemoveCustomerAddressCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        customer.RemoveAddress(command.AddressId);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
