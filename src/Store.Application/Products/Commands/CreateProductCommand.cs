using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Domain.Auditing;
using Store.Domain.Categories;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Application.Products.Commands;

public sealed record CreateProductCommand(
    string Name,
    string Description,
    string Sku,
    decimal Price,
    string Currency,
    int Stock,
    Guid CategoryId) : ICommand<Guid>;

internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Sku).NotEmpty().Length(3, 32);
        // v1 (ADR-044): preço deve ser maior que zero (produto gratuito não é suportado).
        RuleFor(x => x.Price).GreaterThan(0).WithMessage("Preço deve ser maior que zero.");
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Stock).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class CreateProductCommandHandler : ICommandHandler<CreateProductCommand, Guid>
{
    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categories;
    private readonly IInventoryMovementService _movements;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateProductCommand> _validator;

    public CreateProductCommandHandler(
        IProductRepository products,
        ICategoryRepository categories,
        IInventoryMovementService movements,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<CreateProductCommand> validator)
    {
        _products = products;
        _categories = categories;
        _movements = movements;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var sku = new Sku(command.Sku);
        if (await _products.ExistsBySkuAsync(sku.Value, cancellationToken))
            throw new ValidationException($"Já existe produto com o SKU '{sku.Value}'.");

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), command.CategoryId);
        // Delete lógico (ADR-038): não associar produto a categoria removida.
        if (category.IsDeleted)
            throw new BusinessRuleException("Não é possível associar o produto a uma categoria removida.");

        var price = new Money(command.Price, command.Currency);
        var product = new Product(command.Name, command.Description, sku, price, command.Stock, command.CategoryId);

        _products.Add(product);

        // Estoque inicial > 0 entra no livro-razão como InitialStock.
        if (product.Stock > 0)
            await _movements.RecordInitialStockAsync(product, cancellationToken);

        await _audit.LogAsync(
            AdminAuditAction.ProductCreated,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" criado (SKU {product.Sku.Value}).",
            after: new { product.Name, Sku = product.Sku.Value, command.Price, command.Currency, command.Stock },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return product.Id;
    }
}
