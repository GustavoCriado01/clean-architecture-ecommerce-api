using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Auditing;
using Store.Domain.Categories;

namespace Store.Application.Categories.Commands;

public sealed record CreateCategoryCommand(string Name, string Slug) : ICommand<Guid>;

internal sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.Slug).NotEmpty().Length(2, 100);
    }
}

internal sealed class CreateCategoryCommandHandler : ICommandHandler<CreateCategoryCommand, Guid>
{
    private readonly ICategoryRepository _categories;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCategoryCommand> _validator;

    public CreateCategoryCommandHandler(
        ICategoryRepository categories,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<CreateCategoryCommand> validator)
    {
        _categories = categories;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var slug = command.Slug.Trim().ToLowerInvariant();
        if (await _categories.ExistsBySlugAsync(slug, cancellationToken))
            throw new ValidationException($"Já existe categoria com o slug '{slug}'.");

        var category = new Category(command.Name, slug);
        _categories.Add(category);

        await _audit.LogAsync(
            AdminAuditAction.CategoryCreated,
            AuditedEntityType.Category,
            category.Id.ToString(),
            category.Name,
            $"Categoria \"{category.Name}\" criada (slug {slug}).",
            after: new { category.Name, Slug = slug },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return category.Id;
    }
}
