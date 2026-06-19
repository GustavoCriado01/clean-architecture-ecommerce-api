using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record ActivateProductCommand(Guid ProductId) : ICommand;

internal sealed class ActivateProductCommandValidator : AbstractValidator<ActivateProductCommand>
{
    public ActivateProductCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}

internal sealed class ActivateProductCommandHandler : ICommandHandler<ActivateProductCommand>
{
    private readonly IProductRepository _products;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ActivateProductCommand> _validator;

    public ActivateProductCommandHandler(
        IProductRepository products,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<ActivateProductCommand> validator)
    {
        _products = products;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ActivateProductCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        product.Activate();
        _products.Update(product);

        await _audit.LogAsync(
            AdminAuditAction.ProductActivated,
            AuditedEntityType.Product,
            product.Id.ToString(),
            product.Name,
            $"Produto \"{product.Name}\" ativado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
