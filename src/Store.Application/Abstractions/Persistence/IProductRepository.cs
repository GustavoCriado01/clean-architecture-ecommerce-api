using Store.Application.Common;
using Store.Domain.Products;

namespace Store.Application.Abstractions.Persistence;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken);
    Task<PagedResult<Product>> ListAsync(PaginationRequest pagination, CancellationToken cancellationToken);
    Task<PagedResult<Product>> SearchAsync(
        string? term,
        Guid? categoryId,
        bool? isActive,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    void Add(Product product);
    void Update(Product product);
}
