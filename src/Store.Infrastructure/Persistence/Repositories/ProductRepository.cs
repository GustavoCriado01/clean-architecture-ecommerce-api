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
        _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return [];
        return await _db.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .Where(p => ids.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken)
    {
        var target = new Sku(sku);
        // Delete lógico (ADR-038): SKU de produto removido fica livre para reuso.
        return await _db.Products
            .AnyAsync(p => p.Sku == target && !p.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> ListByCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        return await _db.Products
            .Where(p => p.CategoryId == categoryId)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<Product>> SearchBySkuAsync(
        string? term,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        // Como Sku é VO via ValueConverter, ILike sobre EF.Property nem sempre é
        // traduzível. Para autocomplete admin (PaginationRequest small), carregamos
        // todos os produtos e filtramos/ordenamos em memória. Para catálogos acima
        // de ~50k SKUs, migrar para SQL bruto seria o passo seguinte.
        var products = await _db.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .ToListAsync(cancellationToken);

        var normalized = (term ?? string.Empty).Trim().ToUpperInvariant();
        IEnumerable<Product> filtered = normalized.Length == 0
            ? products
            : products.Where(p =>
                p.Sku.Value.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                p.Name.Contains(normalized, StringComparison.OrdinalIgnoreCase));

        var ordered = filtered
            .OrderBy(p => p.Sku.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var total = ordered.Count;
        var page = ordered
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToList();

        return new PagedResult<Product>(page, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyList<string>> SearchSkusAsync(
        string? term,
        int limit,
        CancellationToken cancellationToken)
    {
        // Sku é Value Object via ValueConverter, e ILike sobre EF.Property<string>
        // não é traduzível em todos os providers. Para autocomplete de admin,
        // carregar a lista de Skus em memória e filtrar é simples e escala bem
        // até dezenas de milhares de produtos. Acima disso, um índice GIN +
        // raw SQL seria o passo seguinte.
        var safeLimit = limit <= 0 ? 10 : Math.Min(limit, 50);

        var products = await _db.Products
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .ToListAsync(cancellationToken);

        var normalized = (term ?? string.Empty).Trim().ToUpperInvariant();
        IEnumerable<string> skus = products.Select(p => p.Sku.Value);

        if (normalized.Length > 0)
            skus = skus.Where(s => s.Contains(normalized, StringComparison.OrdinalIgnoreCase));

        return skus
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .Take(safeLimit)
            .ToList();
    }

    public async Task<PagedResult<Product>> ListAsync(
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        // Listagem pública (Store): nunca exibe removidos (ADR-038).
        var query = _db.Products.Include(p => p.Images).Where(p => !p.IsDeleted);
        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(items, pagination.Page, pagination.Take, total);
    }

    public Task<PagedResult<Product>> SearchAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        PaginationRequest pagination,
        CancellationToken cancellationToken) =>
        // Busca pública (Store): sempre exclui removidos (ADR-038).
        SearchCoreAsync(term, categoryId, isActive, SoftDeleteScope.NotDeleted, pagination, cancellationToken);

    public Task<PagedResult<Product>> SearchForAdminAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        SoftDeleteScope scope,
        PaginationRequest pagination,
        CancellationToken cancellationToken) =>
        SearchCoreAsync(term, categoryId, isActive, scope, pagination, cancellationToken);

    private async Task<PagedResult<Product>> SearchCoreAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        SoftDeleteScope scope,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Products.Include(p => p.Images).AsQueryable();

        query = scope switch
        {
            SoftDeleteScope.NotDeleted => query.Where(p => !p.IsDeleted),
            SoftDeleteScope.OnlyDeleted => query.Where(p => p.IsDeleted),
            _ => query,
        };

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
