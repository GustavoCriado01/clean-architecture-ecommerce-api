using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Categories;

namespace Store.Application.Categories.Commands;

/// <summary>
/// Restaura uma categoria removida logicamente (ADR-038). Bloqueia se o slug já
/// estiver em uso por outra categoria ativa. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record RestoreCategoryCommand(Guid CategoryId) : ICommand;

internal sealed class RestoreCategoryCommandValidator : AbstractValidator<RestoreCategoryCommand>
{
    public RestoreCategoryCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}

internal sealed class RestoreCategoryCommandHandler : ICommandHandler<RestoreCategoryCommand>
{
    private readonly ICategoryRepository _categories;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RestoreCategoryCommand> _validator;

    public RestoreCategoryCommandHandler(
        ICategoryRepository categories,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RestoreCategoryCommand> validator)
    {
        _categories = categories;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RestoreCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), command.CategoryId);

        // ExistsBySlugAsync ignora removidos: true apenas se OUTRA categoria ativa
        // já usa o slug (ADR-038).
        if (await _categories.ExistsBySlugAsync(category.Slug, cancellationToken))
            throw new BusinessRuleException(
                $"Não é possível restaurar: o slug \"{category.Slug}\" já está em uso por outra categoria ativa.");

        category.Restore(adminId, _clock.UtcNow);
        _categories.Update(category);

        await _audit.LogAsync(
            AdminAuditAction.CategoryRestored,
            AuditedEntityType.Category,
            category.Id.ToString(),
            category.Name,
            $"Categoria \"{category.Name}\" restaurada.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
