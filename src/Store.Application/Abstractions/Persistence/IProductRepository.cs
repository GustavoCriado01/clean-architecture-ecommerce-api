using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Abstractions.Persistence;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>Carrega produtos por id (com imagens), sem ordem garantida. Usado pela curadoria de vitrine.</summary>
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> ListByCategoryAsync(Guid categoryId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> SearchSkusAsync(string? term, int limit, CancellationToken cancellationToken);
    Task<PagedResult<Product>> SearchBySkuAsync(
        string? term,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    Task<PagedResult<Product>> ListAsync(PaginationRequest pagination, CancellationToken cancellationToken);
    Task<PagedResult<Product>> SearchAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    /// <summary>
    /// Busca administrativa com escopo de delete lógico (ADR-038). Permite incluir
    /// removidos. Nunca exposta em endpoints públicos/da Store.
    /// </summary>
    Task<PagedResult<Product>> SearchForAdminAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        SoftDeleteScope scope,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    void Add(Product product);
    void Update(Product product);
}
