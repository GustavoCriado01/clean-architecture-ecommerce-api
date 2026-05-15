using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;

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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ActivateCategoryCommand> _validator;

    public ActivateCategoryCommandHandler(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<ActivateCategoryCommand> validator)
    {
        _categories = categories;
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
