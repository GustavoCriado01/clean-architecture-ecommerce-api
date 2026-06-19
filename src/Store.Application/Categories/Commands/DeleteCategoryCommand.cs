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
/// Delete lógico de categoria (ADR-038). Bloqueia se houver produtos não removidos
/// associados — o admin deve mover/remover os produtos antes. A categoria é
/// preservada para snapshots/histórico. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record DeleteCategoryCommand(Guid CategoryId, string? Reason = null) : ICommand;

internal sealed class DeleteCategoryCommandValidator : AbstractValidator<DeleteCategoryCommand>
{
    public DeleteCategoryCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class DeleteCategoryCommandHandler : ICommandHandler<DeleteCategoryCommand>
{
    private readonly ICategoryRepository _categories;
    private readonly IProductRepository _products;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeleteCategoryCommand> _validator;

    public DeleteCategoryCommandHandler(
        ICategoryRepository categories,
        IProductRepository products,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<DeleteCategoryCommand> validator)
    {
        _categories = categories;
        _products = products;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeleteCategoryCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var category = await _categories.GetByIdAsync(command.CategoryId, cancellationToken)
            ?? throw new NotFoundException(nameof(Category), command.CategoryId);

        // Regra (ADR-038): não remover categoria com produtos ativos (não removidos).
        var products = await _products.ListByCategoryAsync(command.CategoryId, cancellationToken);
        var blocking = products.Count(p => !p.IsDeleted);
        if (blocking > 0)
            throw new BusinessRuleException(
                $"Não é possível remover a categoria: há {blocking} produto(s) associado(s). " +
                "Mova ou remova os produtos antes de remover a categoria.");

        category.SoftDelete(adminId, command.Reason, _clock.UtcNow);
        _categories.Update(category);

        await _audit.LogAsync(
            AdminAuditAction.CategorySoftDeleted,
            AuditedEntityType.Category,
            category.Id.ToString(),
            category.Name,
            $"Categoria \"{category.Name}\" removida logicamente.",
            before: new { category.Name, category.Slug, category.IsActive },
            metadata: command.Reason is null ? null : new { reason = command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
