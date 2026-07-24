using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Application.Customers.Commands;

public sealed record UpdateCustomerCommand(Guid CustomerId, string Name, string Email, string? Phone = null) : ICommand;

internal sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        // Telefone opcional: valida o formato apenas quando informado (opcional ≠ inválido).
        RuleFor(x => x.Phone)
            .Matches(@"^[1-9][0-9]9[0-9]{8}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Telefone inválido. Informe um celular com DDD: (00) 00000-0000.");
    }
}

internal sealed class UpdateCustomerCommandHandler : ICommandHandler<UpdateCustomerCommand>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateCustomerCommand> _validator;

    public UpdateCustomerCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<UpdateCustomerCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateCustomerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var email = new Email(command.Email);
        if (!string.Equals(customer.Email.Value, email.Value, StringComparison.Ordinal)
            && await _customers.ExistsByEmailAsync(email.Value, cancellationToken))
            throw new ValidationException($"Já existe cliente com o e-mail '{email.Value}'.");

        customer.Rename(command.Name);
        customer.ChangeEmail(email);
        customer.SetPhone(command.Phone);
        _customers.Update(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
