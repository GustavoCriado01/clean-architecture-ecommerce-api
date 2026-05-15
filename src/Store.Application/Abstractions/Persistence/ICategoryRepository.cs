using Store.Domain.Categories;

namespace Store.Application.Abstractions.Persistence;

public interface ICategoryRepository
{
    Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Category?> GetBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<bool> ExistsBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<IReadOnlyList<Category>> ListAsync(bool? activeOnly, CancellationToken cancellationToken);
    void Add(Category category);
    void Update(Category category);
}
