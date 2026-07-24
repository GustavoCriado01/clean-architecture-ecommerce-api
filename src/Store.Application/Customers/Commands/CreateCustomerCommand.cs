using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Application.Customers.Commands;

public sealed record CreateCustomerCommand(string Name, string Email, string? Phone = null) : ICommand<Guid>;

internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        // Telefone opcional: valida o formato apenas quando informado (opcional ≠ inválido).
        RuleFor(x => x.Phone)
            .Matches(@"^[1-9][0-9]9[0-9]{8}$")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Telefone inválido. Informe um celular com DDD: (00) 00000-0000.");
    }
}

internal sealed class CreateCustomerCommandHandler : ICommandHandler<CreateCustomerCommand, Guid>
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCustomerCommand> _validator;

    public CreateCustomerCommandHandler(
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IValidator<CreateCustomerCommand> validator)
    {
        _customers = customers;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var email = new Email(command.Email);
        if (await _customers.ExistsByEmailAsync(email.Value, cancellationToken))
            throw new ValidationException($"Já existe cliente com o e-mail '{email.Value}'.");

        var customer = new Customer(command.Name, email, command.Phone);
        _customers.Add(customer);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }
}
