using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Wishlist.Dtos;
using Store.Domain.Customers;
using Store.Domain.Products;

namespace Store.Application.Wishlist.Commands;

/// <summary>
/// Alterna o estado de favorito de um produto. Se já estava favoritado, remove;
/// caso contrário, adiciona. Retorna o estado final.
/// </summary>
public sealed record ToggleWishlistItemCommand(Guid CustomerId, Guid ProductId)
    : ICommand<WishlistToggleResultDto>;

internal sealed class ToggleWishlistItemCommandHandler
    : ICommandHandler<ToggleWishlistItemCommand, WishlistToggleResultDto>
{
    private readonly IWishlistRepository _wishlist;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ToggleWishlistItemCommandHandler(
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

    public async Task<WishlistToggleResultDto> HandleAsync(
        ToggleWishlistItemCommand command,
        CancellationToken cancellationToken)
    {
        var existing = await _wishlist.GetAsync(command.CustomerId, command.ProductId, cancellationToken);
        if (existing is not null)
        {
            _wishlist.Remove(existing);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return new WishlistToggleResultDto(IsFavorite: false);
        }

        _ = await _products.GetByIdAsync(command.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), command.ProductId);

        _wishlist.Add(new CustomerWishlistItem(command.CustomerId, command.ProductId, _clock.UtcNow));
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new WishlistToggleResultDto(IsFavorite: true);
    }
}
