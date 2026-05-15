using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Categories;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Application.Products.Commands;

public sealed record UpdateProductCommand(
    Guid ProductId,
    string Name,
    string Description,
    decimal Price,
    string Currency,
    decimal? PromotionalPrice,
    Guid CategoryId) : ICommand;

internal sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.PromotionalPrice).GreaterThanOrEqualTo(0).When(x => x.PromotionalPrice.HasValue);
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class UpdateProductCommandHandler : ICommandHandler<UpdateProductCommand>
{
    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categories;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateProductCommand> _validator;

    public UpdateProductCommandHandler(
        IProductRepository products,
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<UpdateProductCommand> validator)
    {
        _products = products;
        _categories = categories;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        if (product.CategoryId != command.CategoryId)
        {
            _ = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
                ?? throw new NotFoundException(nameof(Category), command.CategoryId);
            product.AssignToCategory(command.CategoryId);
        }

        product.Rename(command.Name);
        product.UpdateDescription(command.Description);
        product.ChangePrice(new Money(command.Price, command.Currency));

        if (command.PromotionalPrice.HasValue)
            product.ApplyPromotionalPrice(new Money(command.PromotionalPrice.Value, command.Currency));
        else
            product.RemovePromotionalPrice();

        _products.Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
