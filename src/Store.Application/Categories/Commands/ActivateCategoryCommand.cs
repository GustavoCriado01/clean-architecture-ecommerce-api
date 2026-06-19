using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Categories.Commands;

public sealed record ActivateCategoryCommand(Guid CategoryId) : ICommand;

internal sealed class ActivateCategoryCommandValidator : AbstractValidator<ActivateCategoryCommand>
{
    public ActivateCategoryCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class ActivateCategoryCommandHandler : ICommandHandler<ActivateCategoryCommand>
{
    private readonly ICategoryRepository _categories;
    private readonly IProductRepository _products;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ActivateCategoryCommand> _validator;

    public ActivateCategoryCommandHandler(
        ICategoryRepository categories,
        IProductRepository products,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<ActivateCategoryCommand> validator)
    {
        _categories = categories;
        _products = products;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ActivateCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Categories.Category), command.CategoryId);

        category.Activate();
        _categories.Update(category);

        var products = await _products.ListByCategoryAsync(command.CategoryId, cancellationToken);
        foreach (var product in products)
        {
            if (product.IsActive) continue;
            product.Activate();
            _products.Update(product);
        }

        await _audit.LogAsync(
            AdminAuditAction.CategoryActivated,
            AuditedEntityType.Category,
            category.Id.ToString(),
            category.Name,
            $"Categoria \"{category.Name}\" ativada.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
