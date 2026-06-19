using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Customers;

namespace Store.Application.Wishlist.Commands;

/// <summary>
/// União dos favoritos locais (anônimos) com os do backend no login.
/// Estratégia: UNIÃO — nunca remove o que já existe no backend, só adiciona o
/// que falta. Idempotente; produtos inexistentes são ignorados. Retorna os ids
/// finais (mais recentes primeiro).
/// </summary>
public sealed record MergeWishlistCommand(Guid CustomerId, IReadOnlyList<Guid> ProductIds)
    : ICommand<IReadOnlyList<Guid>>;

internal sealed class MergeWishlistCommandHandler
    : ICommandHandler<MergeWishlistCommand, IReadOnlyList<Guid>>
{
    private readonly IWishlistRepository _wishlist;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public MergeWishlistCommandHandler(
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

    public async Task<IReadOnlyList<Guid>> HandleAsync(
        MergeWishlistCommand command,
        CancellationToken cancellationToken)
    {
        var distinct = command.ProductIds.Distinct().ToArray();
        if (distinct.Length > 0)
        {
            var alreadyFavorited = await _wishlist.GetFavoritedProductIdsAsync(
                command.CustomerId, distinct, cancellationToken);

            var added = false;
            foreach (var productId in distinct)
            {
                if (alreadyFavorited.Contains(productId)) continue;

                // Ignora produtos que não existem mais (não falha a sincronização).
                var product = await _products.GetByIdAsync(productId, cancellationToken);
                if (product is null) continue;

                _wishlist.Add(new CustomerWishlistItem(command.CustomerId, productId, _clock.UtcNow));
                added = true;
            }

            if (added)
                await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await _wishlist.ListProductIdsAsync(command.CustomerId, cancellationToken);
    }
}
