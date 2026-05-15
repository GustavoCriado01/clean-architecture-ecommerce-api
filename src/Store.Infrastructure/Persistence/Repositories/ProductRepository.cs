using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class ProductRepository : IProductRepository
{
    private readonly StoreDbContext _db;

    public ProductRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken)
    {
        var target = new Sku(sku);
        return await _db.Products
            .AnyAsync(p => p.Sku == target, cancellationToken);
    }

    public async Task<PagedResult<Product>> ListAsync(
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Products.AsQueryable();
        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<PagedResult<Product>> SearchAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Products.AsQueryable();

        if (!string.IsNullOrWhiteSpace(term))
        {
            var pattern = $"%{term.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Name, pattern));
        }

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, pagination.Page, pagination.Take, total);
    }

    public void Add(Product product) => _db.Products.Add(product);

    public void Update(Product product) => _db.Products.Update(product);
}
