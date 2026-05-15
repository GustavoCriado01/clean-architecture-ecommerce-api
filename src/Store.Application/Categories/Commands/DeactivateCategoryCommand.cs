using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;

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
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeactivateCategoryCommand> _validator;

    public DeactivateCategoryCommandHandler(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        IValidator<DeactivateCategoryCommand> validator)
    {
        _categories = categories;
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
