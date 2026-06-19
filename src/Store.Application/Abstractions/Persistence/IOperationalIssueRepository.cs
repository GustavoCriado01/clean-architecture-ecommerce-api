using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Application.Abstractions.Persistence;

public interface IOperationalIssueRepository
{
    Task<OrderOperationalIssue?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Issue ABERTA (Open/InProgress) de um tipo específico para um pedido — usada para deduplicar.</summary>
    Task<OrderOperationalIssue?> GetOpenByOrderAndTypeAsync(
        Guid orderId, OperationalIssueType type, CancellationToken cancellationToken);

    Task<PagedResult<OrderOperationalIssue>> SearchAsync(
        OperationalIssueFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);

    /// <summary>Issues retryable (Open/InProgress) de um tipo, ordenadas pela mais antiga (Worker).</summary>
    Task<IReadOnlyList<OrderOperationalIssue>> GetRetryableAsync(
        OperationalIssueType type, int maxRetryCount, int batchSize, CancellationToken cancellationToken);

    void Add(OrderOperationalIssue issue);
    void Update(OrderOperationalIssue issue);
}
