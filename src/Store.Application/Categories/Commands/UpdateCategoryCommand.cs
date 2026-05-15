using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;

namespace Store.Application.Categories.Commands;

public sealed record UpdateCategoryCommand(Guid CategoryId, string Name, string Slug) : ICommand;

internal sealed class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.Slug).NotEmpty().Length(2, 100);
    }
}

internal sealed class UpdateCategoryCommandHandler : ICommandHandler<UpdateCategoryCommand>
{
    private readonly ICategoryRepository _categories;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateCategoryCommand> _validator;

    public UpdateCategoryCommandHandler(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<UpdateCategoryCommand> validator)
    {
        _categories = categories;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Categories.Category), command.CategoryId);

        var newSlug = command.Slug.Trim().ToLowerInvariant();
        if (!string.Equals(category.Slug, newSlug, StringComparison.Ordinal)
            && await _categories.ExistsBySlugAsync(newSlug, cancellationToken))
            throw new ValidationException($"Já existe categoria com o slug '{newSlug}'.");

        category.Rename(command.Name);
        category.ChangeSlug(newSlug);
        _categories.Update(category);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
