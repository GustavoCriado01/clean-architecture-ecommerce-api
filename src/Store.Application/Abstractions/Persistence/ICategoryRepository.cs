using Store.Application.Common;
using Store.Domain.Categories;

namespace Store.Application.Abstractions.Persistence;

public interface ICategoryRepository
{
    Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Category?> GetBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<bool> ExistsBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<IReadOnlyList<Category>> ListAsync(bool? activeOnly, CancellationToken cancellationToken);
    /// <summary>
    /// Listagem administrativa com escopo de delete lógico (ADR-038). Nunca exposta
    /// em endpoints públicos.
    /// </summary>
    Task<IReadOnlyList<Category>> ListForAdminAsync(
        bool? activeOnly,
        SoftDeleteScope scope,
        CancellationToken cancellationToken);
    void Add(Category category);
    void Update(Category category);
}
