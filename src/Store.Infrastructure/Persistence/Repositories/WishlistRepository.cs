using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Customers;
using Store.Domain.Products;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class WishlistRepository : IWishlistRepository
{
    private readonly StoreDbContext _db;

    public WishlistRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsAsync(Guid customerId, Guid productId, CancellationToken cancellationToken) =>
        _db.WishlistItems
            .AsNoTracking()
            .AnyAsync(w => w.CustomerId == customerId && w.ProductId == productId, cancellationToken);

    public Task<CustomerWishlistItem?> GetAsync(Guid customerId, Guid productId, CancellationToken cancellationToken) =>
        _db.WishlistItems
            .FirstOrDefaultAsync(w => w.CustomerId == customerId && w.ProductId == productId, cancellationToken);

    public void Add(CustomerWishlistItem item) => _db.WishlistItems.Add(item);

    public void Remove(CustomerWishlistItem item) => _db.WishlistItems.Remove(item);

    public Task RemoveAllForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        _db.WishlistItems
            .Where(w => w.CustomerId == customerId)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<PagedResult<Product>> ListProductsAsync(
        Guid customerId,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        // Join wishlist→produto, mais recentes primeiro. Projeção feita no banco
        // para evitar N+1; Include(Images) para montar o card completo.
        var query =
            from w in _db.WishlistItems.AsNoTracking()
            where w.CustomerId == customerId
            join p in _db.Products.Include(p => p.Images) on w.ProductId equals p.Id
            orderby w.CreatedAt descending
            select p;

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyList<Guid>> ListProductIdsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        return await _db.WishlistItems
            .AsNoTracking()
            .Where(w => w.CustomerId == customerId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => w.ProductId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<Guid>> GetFavoritedProductIdsAsync(
        Guid customerId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
            return new HashSet<Guid>();

        var matched = await _db.WishlistItems
            .AsNoTracking()
            .Where(w => w.CustomerId == customerId && productIds.Contains(w.ProductId))
            .Select(w => w.ProductId)
            .ToListAsync(cancellationToken);

        return matched.ToHashSet();
    }
}
