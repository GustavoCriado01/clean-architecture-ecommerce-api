using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record DeactivateProductCommand(Guid ProductId) : ICommand;

internal sealed class DeactivateProductCommandValidator : AbstractValidator<DeactivateProductCommand>
{
    public DeactivateProductCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}

internal sealed class DeactivateProductCommandHandler : ICommandHandler<DeactivateProductCommand>
{
    private readonly IProductRepository _products;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeactivateProductCommand> _validator;

    public DeactivateProductCommandHandler(
        IProductRepository products,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<DeactivateProductCommand> validator)
    {
        _products = products;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeactivateProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        product.Deactivate();
        _products.Update(product);

        await _audit.LogAsync(
            AdminAuditAction.ProductDeactivated,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" desativado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
