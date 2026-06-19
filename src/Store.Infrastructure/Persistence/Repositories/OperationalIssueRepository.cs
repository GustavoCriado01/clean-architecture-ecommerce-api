using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OperationalIssueRepository : IOperationalIssueRepository
{
    private static readonly OperationalIssueStatus[] OpenStatuses =
        { OperationalIssueStatus.Open, OperationalIssueStatus.InProgress };

    private readonly StoreDbContext _db;

    public OperationalIssueRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<OrderOperationalIssue?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.OrderOperationalIssues.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public Task<OrderOperationalIssue?> GetOpenByOrderAndTypeAsync(
        Guid orderId, OperationalIssueType type, CancellationToken cancellationToken) =>
        _db.OrderOperationalIssues
            .Where(i => i.OrderId == orderId && i.IssueType == type && OpenStatuses.Contains(i.Status))
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<OrderOperationalIssue>> SearchAsync(
        OperationalIssueFilters filters, PaginationRequest pagination, CancellationToken cancellationToken)
    {
        var query = _db.OrderOperationalIssues.AsQueryable();

        if (filters.Status.HasValue) query = query.Where(i => i.Status == filters.Status.Value);
        if (filters.Type.HasValue) query = query.Where(i => i.IssueType == filters.Type.Value);
        if (filters.Severity.HasValue) query = query.Where(i => i.Severity == filters.Severity.Value);
        if (filters.OrderId.HasValue) query = query.Where(i => i.OrderId == filters.OrderId.Value);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            // Prioriza a fila: mais severas primeiro, depois mais recentes.
            .OrderByDescending(i => i.Severity)
            .ThenByDescending(i => i.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderOperationalIssue>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyList<OrderOperationalIssue>> GetRetryableAsync(
        OperationalIssueType type, int maxRetryCount, int batchSize, CancellationToken cancellationToken) =>
        await _db.OrderOperationalIssues
            .Where(i => i.IssueType == type
                && OpenStatuses.Contains(i.Status)
                && i.RetryCount < maxRetryCount)
            .OrderBy(i => i.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public void Add(OrderOperationalIssue issue) => _db.OrderOperationalIssues.Add(issue);

    public void Update(OrderOperationalIssue issue) => _db.OrderOperationalIssues.Update(issue);
}
