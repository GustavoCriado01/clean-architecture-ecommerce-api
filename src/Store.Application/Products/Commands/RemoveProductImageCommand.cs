using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Products.Commands;

public sealed record RemoveProductImageCommand(Guid ProductId, Guid ImageId) : ICommand;

internal sealed class RemoveProductImageCommandValidator : AbstractValidator<RemoveProductImageCommand>
{
    public RemoveProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ImageId).NotEmpty();
    }
}

internal sealed class RemoveProductImageCommandHandler : ICommandHandler<RemoveProductImageCommand>
{
    private readonly IProductRepository _products;
    private readonly IFileStorageProvider _storage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RemoveProductImageCommand> _validator;

    public RemoveProductImageCommandHandler(
        IProductRepository products,
        IFileStorageProvider storage,
        IUnitOfWork unitOfWork,
        IValidator<RemoveProductImageCommand> validator)
    {
        _products = products;
        _storage = storage;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RemoveProductImageCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var product = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        var removed = product.RemoveImage(command.ImageId);

        _products.Update(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Best-effort: apaga original e thumbnail do storage após o commit.
        var thumbKey = StorageKeys.ProductImageThumbnail(product.Id, removed.Id);
        try
        {
            await _storage.DeleteAsync(removed.StorageKey, cancellationToken);
            await _storage.DeleteAsync(thumbKey, cancellationToken);
        }
        catch
        {
            // Não falha a operação se o storage estiver indisponível; o registro
            // já foi removido do banco. Limpeza órfã pode ser feita por job.
        }
    }
}
