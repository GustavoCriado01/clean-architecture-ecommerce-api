using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Wishlist.Commands;

/// <summary>Remove um produto dos favoritos do cliente (idempotente).</summary>
public sealed record RemoveWishlistItemCommand(Guid CustomerId, Guid ProductId) : ICommand;

internal sealed class RemoveWishlistItemCommandHandler : ICommandHandler<RemoveWishlistItemCommand>
{
    private readonly IWishlistRepository _wishlist;
    private readonly IUnitOfWork _unitOfWork;

    public RemoveWishlistItemCommandHandler(IWishlistRepository wishlist, IUnitOfWork unitOfWork)
    {
        _wishlist = wishlist;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(RemoveWishlistItemCommand command, CancellationToken cancellationToken)
    {
        var item = await _wishlist.GetAsync(command.CustomerId, command.ProductId, cancellationToken);
        if (item is null) return;

        _wishlist.Remove(item);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
