using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Customers;

namespace Store.Application.Carts.Commands;

public sealed record CreateCartCommand(Guid CustomerId) : ICommand<Guid>;

internal sealed class CreateCartCommandValidator : AbstractValidator<CreateCartCommand>
{
    public CreateCartCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}

internal sealed class CreateCartCommandHandler : ICommandHandler<CreateCartCommand, Guid>
{
    private readonly ICartRepository _carts;
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateCartCommand> _validator;

    public CreateCartCommandHandler(
        ICartRepository carts,
        ICustomerRepository customers,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<CreateCartCommand> validator)
    {
        _carts = carts;
        _customers = customers;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var customer = await _customers.GetByIdAsync(command.CustomerId, cancellationToken)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        // Delete lógico (ADR-038): cliente removido não cria carrinho.
        if (customer.IsDeleted)
            throw new BusinessRuleException("Cliente removido não pode criar carrinho.");

        var existing = await _carts.GetByCustomerIdAsync(command.CustomerId, cancellationToken);
        if (existing is not null)
            return existing.Id;

        var cart = new Cart(command.CustomerId, _clock.UtcNow);
        _carts.Add(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return cart.Id;
    }
}
