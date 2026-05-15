using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public enum StockAdjustment
{
    Increase,
    Decrease,
}

public sealed record UpdateStockCommand(Guid ProductId, int Quantity, StockAdjustment Adjustment) : ICommand;

internal sealed class UpdateStockCommandValidator : AbstractValidator<UpdateStockCommand>
{
    public UpdateStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Adjustment).IsInEnum();
    }
}

internal sealed class UpdateStockCommandHandler : ICommandHandler<UpdateStockCommand>
{
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateStockCommand> _validator;

    public UpdateStockCommandHandler(
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IValidator<UpdateStockCommand> validator)
    {
        _products = products;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(UpdateStockCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        if (command.Adjustment == StockAdjustment.Increase)
            product.IncreaseStock(command.Quantity);
        else
            product.DecreaseStock(command.Quantity);

        _products.Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
