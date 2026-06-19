using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Categories;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Application.Products.Commands;

public sealed record UpdateProductCommand(
    Guid ProductId,
    string Name,
    string Description,
    string Sku,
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
        RuleFor(x => x.Sku).NotEmpty().Length(3, 32);
        // v1 (ADR-044): preço (e promocional, quando informado) deve ser maior que zero.
        RuleFor(x => x.Price).GreaterThan(0).WithMessage("Preço deve ser maior que zero.");
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.PromotionalPrice).GreaterThan(0)
            .When(x => x.PromotionalPrice.HasValue)
            .WithMessage("Preço promocional deve ser maior que zero.");
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class UpdateProductCommandHandler : ICommandHandler<UpdateProductCommand>
{
    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categories;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateProductCommand> _validator;

    public UpdateProductCommandHandler(
        IProductRepository products,
        ICategoryRepository categories,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<UpdateProductCommand> validator)
    {
        _products = products;
        _categories = categories;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        // Delete lógico (ADR-038): produto removido não é editável; restaure antes.
        if (product.IsDeleted)
            throw new BusinessRuleException("Produto removido não pode ser editado. Restaure-o primeiro.");

        // Snapshot ANTES das mutações para o diff de auditoria.
        var nameBefore = product.Name;
        var skuBefore = product.Sku.Value;
        var priceBefore = product.Price.Amount;
        var currencyBefore = product.Price.Currency;

        if (product.CategoryId != command.CategoryId)
        {
            var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
                ?? throw new NotFoundException(nameof(Category), command.CategoryId);
            // Delete lógico (ADR-038): não reassociar a categoria removida.
            if (category.IsDeleted)
                throw new BusinessRuleException("Não é possível associar o produto a uma categoria removida.");
            product.AssignToCategory(command.CategoryId);
        }

        // BUGFIX SPRINT — SKU editável. Permite manter o atual (no-op se igual)
        // e bloqueia duplicidade contra outro produto.
        var newSku = new Sku(command.Sku);
        if (!string.Equals(product.Sku.Value, newSku.Value, StringComparison.Ordinal))
        {
            if (await _products.ExistsBySkuAsync(newSku.Value, cancellationToken))
                throw new ValidationException(
                    $"Já existe outro produto com o SKU '{newSku.Value}'.");
            product.ChangeSku(newSku);
        }

        product.Rename(command.Name);
        product.UpdateDescription(command.Description);
        product.ChangePrice(new Money(command.Price, command.Currency));

        if (command.PromotionalPrice.HasValue)
            product.ApplyPromotionalPrice(new Money(command.PromotionalPrice.Value, command.Currency));
        else
            product.RemovePromotionalPrice();

        _products.Update(product);

        await _audit.LogAsync(
            AdminAuditAction.ProductUpdated,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" atualizado.",
            before: new { Name = nameBefore, Sku = skuBefore, Price = priceBefore, Currency = currencyBefore },
            after: new { product.Name, Sku = product.Sku.Value, command.Price, command.Currency },
            cancellationToken: cancellationToken);

        // Mudança de preço gera também um evento dedicado (auditoria fina).
        if (priceBefore != command.Price)
        {
            await _audit.LogAsync(
                AdminAuditAction.ProductPriceChanged,
                AuditedEntityType.Product,
                product.Id.ToString(),
                product.Name,
                $"Preço de \"{product.Name}\" alterado de {Fmt(priceBefore)} para {Fmt(command.Price)} ({command.Currency}).",
                before: new { Price = priceBefore },
                after: new { Price = command.Price },
                cancellationToken: cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string Fmt(decimal amount) =>
        amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
