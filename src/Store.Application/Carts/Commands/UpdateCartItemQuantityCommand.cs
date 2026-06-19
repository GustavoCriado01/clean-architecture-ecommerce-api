using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Products;

namespace Store.Application.Carts.Commands;

public sealed record UpdateCartItemQuantityCommand(Guid CartId, Guid ProductId, int Quantity) : ICommand;

internal sealed class UpdateCartItemQuantityCommandValidator : AbstractValidator<UpdateCartItemQuantityCommand>
{
    public UpdateCartItemQuantityCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

internal sealed class UpdateCartItemQuantityCommandHandler : ICommandHandler<UpdateCartItemQuantityCommand>
{
    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpdateCartItemQuantityCommand> _validator;

    public UpdateCartItemQuantityCommandHandler(
        ICartRepository carts,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UpdateCartItemQuantityCommand> validator)
    {
        _carts = carts;
        _products = products;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateCartItemQuantityCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        cart.ChangeItemQuantity(product, command.Quantity);
        cart.Touch(_clock.UtcNow);
        _carts.Update(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
