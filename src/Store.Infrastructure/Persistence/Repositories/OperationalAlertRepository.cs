using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class OperationalAlertRepository : IOperationalAlertRepository
{
    private readonly StoreDbContext _db;

    public OperationalAlertRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<OperationalAlert?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.OperationalAlerts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<OperationalAlert?> GetActiveByDedupKeyAsync(string dedupKey, CancellationToken cancellationToken) =>
        _db.OperationalAlerts.FirstOrDefaultAsync(
            a => a.DedupKey == dedupKey
                && (a.Status == OperationalAlertStatus.Open || a.Status == OperationalAlertStatus.Acknowledged),
            cancellationToken);

    public Task<OperationalAlert?> GetMostRecentByDedupKeyAsync(string dedupKey, CancellationToken cancellationToken) =>
        _db.OperationalAlerts
            .Where(a => a.DedupKey == dedupKey)
            .OrderByDescending(a => a.UpdatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<OperationalAlert>> GetActiveByTypeAsync(
        OperationalAlertType type, int batchSize, CancellationToken cancellationToken) =>
        await _db.OperationalAlerts
            .Where(a => a.Type == type
                && (a.Status == OperationalAlertStatus.Open || a.Status == OperationalAlertStatus.Acknowledged))
            .OrderBy(a => a.LastOccurredAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<OperationalAlert>> SearchAsync(
        OperationalAlertFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.OperationalAlerts.AsNoTracking().AsQueryable();

        if (filters.Status.HasValue) query = query.Where(a => a.Status == filters.Status.Value);
        if (filters.Severity.HasValue) query = query.Where(a => a.Severity == filters.Severity.Value);
        if (filters.Type.HasValue) query = query.Where(a => a.Type == filters.Type.Value);
        if (!string.IsNullOrWhiteSpace(filters.Source)) query = query.Where(a => a.Source == filters.Source);
        if (!string.IsNullOrWhiteSpace(filters.EntityType)) query = query.Where(a => a.EntityType == filters.EntityType);
        if (!string.IsNullOrWhiteSpace(filters.EntityId)) query = query.Where(a => a.EntityId == filters.EntityId);
        if (filters.OrderId.HasValue) query = query.Where(a => a.OrderId == filters.OrderId.Value);
        if (!string.IsNullOrWhiteSpace(filters.ProviderName)) query = query.Where(a => a.ProviderName == filters.ProviderName);
        if (!string.IsNullOrWhiteSpace(filters.JobName)) query = query.Where(a => a.JobName == filters.JobName);
        if (filters.From.HasValue)
        {
            var from = DateTime.SpecifyKind(filters.From.Value, DateTimeKind.Utc);
            query = query.Where(a => a.LastOccurredAt >= from);
        }
        if (filters.To.HasValue)
        {
            var to = DateTime.SpecifyKind(filters.To.Value, DateTimeKind.Utc);
            query = query.Where(a => a.LastOccurredAt <= to);
        }
        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var pattern = $"%{filters.Search.Trim()}%";
            query = query.Where(a => EF.Functions.ILike(a.Title, pattern) || EF.Functions.ILike(a.Description, pattern));
        }

        var total = await query.LongCountAsync(cancellationToken);
        // Críticos abertos primeiro, depois mais recentes.
        var items = await query
            .OrderByDescending(a => a.Status == OperationalAlertStatus.Open)
            .ThenByDescending(a => a.Severity)
            .ThenByDescending(a => a.LastOccurredAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<OperationalAlert>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<OperationalAlertSummary> GetSummaryAsync(DateTime since, CancellationToken cancellationToken)
    {
        var active = _db.OperationalAlerts.Where(a =>
            a.Status == OperationalAlertStatus.Open || a.Status == OperationalAlertStatus.Acknowledged);

        var openTotal = await _db.OperationalAlerts.CountAsync(a => a.Status == OperationalAlertStatus.Open, cancellationToken);
        var criticalOpen = await _db.OperationalAlerts.CountAsync(
            a => a.Status == OperationalAlertStatus.Open && a.Severity == OperationalAlertSeverity.Critical, cancellationToken);
        var warningOpen = await _db.OperationalAlerts.CountAsync(
            a => a.Status == OperationalAlertStatus.Open && a.Severity == OperationalAlertSeverity.Warning, cancellationToken);
        var newLast24h = await _db.OperationalAlerts.CountAsync(a => a.CreatedAt >= since, cancellationToken);
        _ = active;

        return new OperationalAlertSummary(openTotal, criticalOpen, warningOpen, newLast24h);
    }

    public void Add(OperationalAlert alert) => _db.OperationalAlerts.Add(alert);
    public void Update(OperationalAlert alert) => _db.OperationalAlerts.Update(alert);
}
