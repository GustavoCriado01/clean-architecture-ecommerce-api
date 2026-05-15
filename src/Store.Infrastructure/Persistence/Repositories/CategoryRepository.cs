using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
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

    public Task<bool> ExistsBySlugAsync(string slug, CancellationToken cancellationToken) =>
        _db.Categories.AnyAsync(c => c.Slug == slug, cancellationToken);

    public async Task<IReadOnlyList<Category>> ListAsync(bool? activeOnly, CancellationToken cancellationToken)
    {
        var query = _db.Categories.AsQueryable();
        if (activeOnly is true)
            query = query.Where(c => c.IsActive);

        return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
    }

    public void Add(Category category) => _db.Categories.Add(category);

    public void Update(Category category) => _db.Categories.Update(category);
}
