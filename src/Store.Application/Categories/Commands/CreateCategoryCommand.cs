using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCategoryCommand> _validator;

    public CreateCategoryCommandHandler(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<CreateCategoryCommand> validator)
    {
        _categories = categories;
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return category.Id;
    }
}
