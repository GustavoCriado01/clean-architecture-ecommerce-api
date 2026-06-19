using Store.Application.Common;
using Store.Domain.Customers;

namespace Store.Application.Abstractions.Persistence;

public interface ICustomerRepository
{
    Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Customer?> GetByEmailAsync(string email, CancellationToken cancellationToken);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken);
    Task<PagedResult<CustomerSearchProjection>> SearchAsync(
        string? search,
        SoftDeleteScope scope,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>
    /// Batch lookup used by tracking queries to avoid N+1 when resolving
    /// `ChangedByUserName` for each history entry.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetNamesByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken);

    void Add(Customer customer);
    void Update(Customer customer);
}
