using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Carts;
using Store.Domain.Products;

namespace Store.Application.Carts.Commands;

public sealed record AddItemToCartCommand(Guid CartId, Guid ProductId, int Quantity) : ICommand;

internal sealed class AddItemToCartCommandValidator : AbstractValidator<AddItemToCartCommand>
{
    public AddItemToCartCommandValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

internal sealed class AddItemToCartCommandHandler : ICommandHandler<AddItemToCartCommand>
{
    private readonly ICartRepository _carts;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<AddItemToCartCommand> _validator;

    public AddItemToCartCommandHandler(
        ICartRepository carts,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IValidator<AddItemToCartCommand> validator)
    {
        _carts = carts;
        _products = products;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(AddItemToCartCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var cart = await _carts.GetByIdAsync(command.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), command.CartId);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        cart.AddItem(product, command.Quantity);
        _carts.Update(cart);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
