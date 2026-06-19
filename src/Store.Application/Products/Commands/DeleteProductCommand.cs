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
/// Delete lógico de produto (ADR-038). Não remove fisicamente: o produto some da
/// Store e não pode ser vendido, mas é preservado para pedidos antigos (snapshot),
/// estoque, movimentações e auditoria. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record DeleteProductCommand(Guid ProductId, string? Reason = null) : ICommand;

internal sealed class DeleteProductCommandValidator : AbstractValidator<DeleteProductCommand>
{
    public DeleteProductCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class DeleteProductCommandHandler : ICommandHandler<DeleteProductCommand>
{
    private readonly IProductRepository _products;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeleteProductCommand> _validator;

    public DeleteProductCommandHandler(
        IProductRepository products,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<DeleteProductCommand> validator)
    {
        _products = products;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeleteProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        product.SoftDelete(adminId, command.Reason, _clock.UtcNow);
        _products.Update(product);

        await _audit.LogAsync(
            AdminAuditAction.ProductSoftDeleted,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" removido logicamente.",
            before: new { product.Name, Sku = product.Sku.Value, product.IsActive },
            metadata: command.Reason is null ? null : new { reason = command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
