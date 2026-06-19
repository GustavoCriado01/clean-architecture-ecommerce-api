using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

/// <summary>
/// Restaura um produto removido logicamente (ADR-038). Bloqueia se o SKU já estiver
/// em uso por outro produto ativo (não removido). Apenas Administrador (RBAC na API).
/// </summary>
public sealed record RestoreProductCommand(Guid ProductId) : ICommand;

internal sealed class RestoreProductCommandValidator : AbstractValidator<RestoreProductCommand>
{
    public RestoreProductCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}

internal sealed class RestoreProductCommandHandler : ICommandHandler<RestoreProductCommand>
{
    private readonly IProductRepository _products;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RestoreProductCommand> _validator;

    public RestoreProductCommandHandler(
        IProductRepository products,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RestoreProductCommand> validator)
    {
        _products = products;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RestoreProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        // Conflito de unicidade: ExistsBySkuAsync ignora removidos, então retorna
        // true apenas se OUTRO produto ativo já usa este SKU (ADR-038).
        if (await _products.ExistsBySkuAsync(product.Sku.Value, cancellationToken))
            throw new BusinessRuleException(
                $"Não é possível restaurar: o SKU \"{product.Sku.Value}\" já está em uso por outro produto ativo.");

        product.Restore(adminId, _clock.UtcNow);
        _products.Update(product);

        await _audit.LogAsync(
            AdminAuditAction.ProductRestored,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" restaurado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
