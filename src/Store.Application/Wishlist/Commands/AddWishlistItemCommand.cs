using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Products;

namespace Store.Application.Wishlist.Commands;

/// <summary>Adiciona um produto aos favoritos do cliente (idempotente: não duplica).</summary>
public sealed record AddWishlistItemCommand(Guid CustomerId, Guid ProductId) : ICommand;

internal sealed class AddWishlistItemCommandHandler : ICommandHandler<AddWishlistItemCommand>
{
    private readonly IWishlistRepository _wishlist;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public AddWishlistItemCommandHandler(
        IWishlistRepository wishlist,
        IProductRepository products,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _wishlist = wishlist;
        _products = products;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task HandleAsync(AddWishlistItemCommand command, CancellationToken cancellationToken)
    {
        if (await _wishlist.ExistsAsync(command.CustomerId, command.ProductId, cancellationToken))
            return;

        _ = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        _wishlist.Add(new CustomerWishlistItem(command.CustomerId, command.ProductId, _clock.UtcNow));
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
