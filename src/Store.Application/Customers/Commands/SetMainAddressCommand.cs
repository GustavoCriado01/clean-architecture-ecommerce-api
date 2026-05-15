using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Customers.Commands;

public sealed record SetMainAddressCommand(Guid CustomerId, Guid AddressId) : ICommand;

internal sealed class SetMainAddressCommandValidator : AbstractValidator<SetMainAddressCommand>
{
    public SetMainAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AddressId).NotEmpty();
    }
}

internal sealed class SetMainAddressCommandHandler : ICommandHandler<SetMainAddressCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetMainAddressCommand> _validator;

    public SetMainAddressCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<SetMainAddressCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SetMainAddressCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        customer.MarkAddressAsPrimary(command.AddressId);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
