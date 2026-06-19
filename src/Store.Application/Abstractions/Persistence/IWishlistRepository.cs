using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Products;

namespace Store.Application.Abstractions.Persistence;

public interface IWishlistRepository
{
    Task<bool> ExistsAsync(Guid customerId, Guid productId, CancellationToken cancellationToken);

    Task<CustomerWishlistItem?> GetAsync(Guid customerId, Guid productId, CancellationToken cancellationToken);

    void Add(CustomerWishlistItem item);

    void Remove(CustomerWishlistItem item);

    /// <summary>
    /// Remove todos os itens de wishlist de um cliente (LGPD/anonimização — ADR-045).
    /// Idempotente: zero itens não é erro.
    /// </summary>
    Task RemoveAllForCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Produtos favoritados pelo cliente, mais recentes primeiro, paginados.
    /// Faz o join wishlist→produto no banco para evitar N+1.
    /// </summary>
    Task<PagedResult<Product>> ListProductsAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>Ids dos produtos favoritados, mais recentes primeiro.</summary>
    Task<IReadOnlyList<Guid>> ListProductIdsAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Dentre <paramref name="productIds"/>, quais estão favoritados pelo cliente.
    /// Usado para montar cards/listagens sem N+1.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetFavoritedProductIdsAsync(
        Guid customerId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);
}
