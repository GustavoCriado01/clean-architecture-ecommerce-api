using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Categories;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class CategoryRepository : ICategoryRepository
{
    private readonly StoreDbContext _db;

    public CategoryRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Category?> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        _db.Categories.FirstOrDefaultAsync(c => c.Slug == slug, cancellationToken);

    // Delete lógico (ADR-038): slug de categoria removida fica livre para reuso.
    public Task<bool> ExistsBySlugAsync(string slug, CancellationToken cancellationToken) =>
        _db.Categories.AnyAsync(c => c.Slug == slug && !c.IsDeleted, cancellationToken);

    public async Task<IReadOnlyList<Category>> ListAsync(bool? activeOnly, CancellationToken cancellationToken)
    {
        // Listagem pública/operacional padrão: nunca exibe removidos (ADR-038).
        var query = _db.Categories.Where(c => !c.IsDeleted);
        if (activeOnly is true)
            query = query.Where(c => c.IsActive);

        return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> ListForAdminAsync(
        bool? activeOnly,
        SoftDeleteScope scope,
        CancellationToken cancellationToken)
    {
        var query = scope switch
        {
            SoftDeleteScope.NotDeleted => _db.Categories.Where(c => !c.IsDeleted),
            SoftDeleteScope.OnlyDeleted => _db.Categories.Where(c => c.IsDeleted),
            _ => _db.Categories.AsQueryable(),
        };

        if (activeOnly is true)
            query = query.Where(c => c.IsActive);

        return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
    }

    public void Add(Category category) => _db.Categories.Add(category);

    public void Update(Category category) => _db.Categories.Update(category);
}
