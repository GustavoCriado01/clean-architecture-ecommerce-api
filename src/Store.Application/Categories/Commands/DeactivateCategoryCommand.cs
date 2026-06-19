using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Categories.Commands;

public sealed record DeactivateCategoryCommand(Guid CategoryId) : ICommand;

internal sealed class DeactivateCategoryCommandValidator : AbstractValidator<DeactivateCategoryCommand>
{
    public DeactivateCategoryCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class DeactivateCategoryCommandHandler : ICommandHandler<DeactivateCategoryCommand>
{
    private readonly ICategoryRepository _categories;
    private readonly IProductRepository _products;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeactivateCategoryCommand> _validator;

    public DeactivateCategoryCommandHandler(
        ICategoryRepository categories,
        IProductRepository products,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<DeactivateCategoryCommand> validator)
    {
        _categories = categories;
        _products = products;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeactivateCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Categories.Category), command.CategoryId);

        category.Deactivate();
        _categories.Update(category);

        var products = await _products.ListByCategoryAsync(command.CategoryId, cancellationToken);
        foreach (var product in products)
        {
            if (!product.IsActive) continue;
            product.Deactivate();
            _products.Update(product);
        }

        await _audit.LogAsync(
            AdminAuditAction.CategoryDeactivated,
            AuditedEntityType.Category,
            category.Id.ToString(),
            category.Name,
            $"Categoria \"{category.Name}\" desativada.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
