using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Auth.Dtos;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Exceptions;

namespace Store.Application.Auth.Commands;

public sealed record ConfirmEmailCommand(string Email, string Code)
    : ICommand<AuthenticatedUserDto>;

internal sealed class ConfirmEmailCommandValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Code).NotEmpty().Length(4, 10);
    }
}

internal sealed class ConfirmEmailCommandHandler
    : ICommandHandler<ConfirmEmailCommand, AuthenticatedUserDto>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ConfirmEmailCommand> _validator;

    public ConfirmEmailCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<ConfirmEmailCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<AuthenticatedUserDto> HandleAsync(
        ConfirmEmailCommand command,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByEmailAsync(command.Email, cancellationToken);
        if (customer is null)
            throw new NotFoundException(nameof(Customer), command.Email);

        try
        {
            customer.ConfirmEmail(command.Code);
        }
        catch (DomainException ex)
        {
            // Surface as a validation error so the API returns 400 with the
            // human-friendly message — instead of a 409 conflict.
            throw new ValidationException(ex.Message);
        }

        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Acabou de confirmar: e-mail confirmado, sem bloqueio de compra.
        return new AuthenticatedUserDto(customer.Id, customer.Name, customer.Email.Value, customer.Role,
            EmailConfirmed: true, PurchaseBlocked: false);
    }
}
