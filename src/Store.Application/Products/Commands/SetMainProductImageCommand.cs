using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record SetMainProductImageCommand(Guid ProductId, Guid ImageId) : ICommand;

internal sealed class SetMainProductImageCommandValidator : AbstractValidator<SetMainProductImageCommand>
{
    public SetMainProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ImageId).NotEmpty();
    }
}

internal sealed class SetMainProductImageCommandHandler : ICommandHandler<SetMainProductImageCommand>
{
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<SetMainProductImageCommand> _validator;

    public SetMainProductImageCommandHandler(
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IValidator<SetMainProductImageCommand> validator)
    {
        _products = products;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(SetMainProductImageCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        product.SetMainImage(command.ImageId);

        _products.Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
