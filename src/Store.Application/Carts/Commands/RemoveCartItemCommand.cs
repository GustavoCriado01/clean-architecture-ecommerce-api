using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Carts;

namespace Store.Application.Carts.Commands;

public sealed record RemoveCartItemCommand(Guid CartId, Guid ProductId) : ICommand;

internal sealed class RemoveCartItemCommandValidator : AbstractValidator<RemoveCartItemCommand>
{
    public RemoveCartItemCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
    }
}

internal sealed class RemoveCartItemCommandHandler : ICommandHandler<RemoveCartItemCommand>
{
    private readonly ICartRepository _carts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RemoveCartItemCommand> _validator;

    public RemoveCartItemCommandHandler(
        ICartRepository carts,
        IUnitOfWork unitOfWork,
        IValidator<RemoveCartItemCommand> validator)
    {
        _carts = carts;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RemoveCartItemCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        cart.RemoveItem(command.ProductId);
        _carts.Update(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
