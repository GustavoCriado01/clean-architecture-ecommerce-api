using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Carts;

namespace Store.Application.Carts.Commands;

public sealed record ClearCartCommand(Guid CartId) : ICommand;

internal sealed class ClearCartCommandValidator : AbstractValidator<ClearCartCommand>
{
    public ClearCartCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
    }
}

internal sealed class ClearCartCommandHandler : ICommandHandler<ClearCartCommand>
{
    private readonly ICartRepository _carts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ClearCartCommand> _validator;

    public ClearCartCommandHandler(
        ICartRepository carts,
        IUnitOfWork unitOfWork,
        IValidator<ClearCartCommand> validator)
    {
        _carts = carts;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ClearCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        cart.Clear();
        _carts.Update(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
