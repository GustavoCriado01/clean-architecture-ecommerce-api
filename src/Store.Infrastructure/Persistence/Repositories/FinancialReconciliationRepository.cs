using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Finance;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class FinancialReconciliationRepository : IFinancialReconciliationRepository
{
    private static readonly PaymentStatus[] CapturedStatuses =
    {
        PaymentStatus.Approved, PaymentStatus.LateApproved, PaymentStatus.Refunded,
        PaymentStatus.RefundPending, PaymentStatus.RefundFailed, PaymentStatus.Pending,
    };

    private readonly StoreDbContext _db;

    public FinancialReconciliationRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void AddRun(FinancialReconciliationRun run) => _db.FinancialReconciliationRuns.Add(run);
    public void UpdateRun(FinancialReconciliationRun run) => _db.FinancialReconciliationRuns.Update(run);
    public void UpdateItem(FinancialReconciliationItem item) => _db.FinancialReconciliationItems.Update(item);

    public Task<FinancialReconciliationRun?> GetRunByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.FinancialReconciliationRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<FinancialReconciliationItem?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.FinancialReconciliationItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<PagedResult<FinancialReconciliationRun>> SearchRunsAsync(
        FinancialReconciliationRunFilters filters, PaginationRequest pagination, CancellationToken cancellationToken)
    {
        var query = _db.FinancialReconciliationRuns.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filters.Provider)) query = query.Where(r => r.Provider == filters.Provider);
        if (filters.Status.HasValue) query = query.Where(r => r.Status == filters.Status.Value);
        if (filters.From.HasValue)
        {
            var from = DateTime.SpecifyKind(filters.From.Value, DateTimeKind.Utc);
            query = query.Where(r => r.PeriodEnd >= from);
        }
        if (filters.To.HasValue)
        {
            var to = DateTime.SpecifyKind(filters.To.Value, DateTimeKind.Utc);
            query = query.Where(r => r.PeriodStart <= to);
        }

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<FinancialReconciliationRun>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<PagedResult<FinancialReconciliationItem>> SearchItemsAsync(
        FinancialReconciliationItemFilters filters, PaginationRequest pagination, CancellationToken cancellationToken)
    {
        var query = _db.FinancialReconciliationItems.AsNoTracking().Where(i => i.RunId == filters.RunId);

        if (filters.DivergenceType.HasValue) query = query.Where(i => i.DivergenceType == filters.DivergenceType.Value);
        if (filters.Severity.HasValue) query = query.Where(i => i.Severity == filters.Severity.Value);
        if (filters.Status.HasValue) query = query.Where(i => i.Status == filters.Status.Value);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(i => i.Severity)
            .ThenByDescending(i => i.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<FinancialReconciliationItem>(items, pagination.Page, pagination.Take, total);
    }

    public Task<bool> ExistsRunForPeriodAsync(
        string provider, DateTime periodStart, DateTime periodEnd, CancellationToken cancellationToken)
    {
        var start = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
        // Sobreposição de período no mesmo provider (ignora execuções que falharam).
        return _db.FinancialReconciliationRuns.AsNoTracking().AnyAsync(
            r => r.Provider == provider
                && r.Status != FinancialReconciliationStatus.Failed
                && r.PeriodStart < end && r.PeriodEnd > start,
            cancellationToken);
    }

    public async Task<IReadOnlyList<InternalPaymentReconciliationRecord>> GetInternalPaymentsAsync(
        DateTime periodStart, DateTime periodEnd, int max, CancellationToken cancellationToken)
    {
        var start = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);

        // Projeção anônima (owned Money mapeado) e materialização antes de montar o
        // record — evita falha de tradução de construtor com membros de owned no Join.
        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.CreatedAt >= start && p.CreatedAt <= end && CapturedStatuses.Contains(p.Status))
            .Join(_db.Orders.AsNoTracking(), p => p.OrderId, o => o.Id, (p, o) => new
            {
                p.Id,
                p.OrderId,
                o.OrderNumber,
                p.ExternalPaymentId,
                Amount = p.Amount.Amount,
                Currency = p.Amount.Currency,
                p.Status,
                p.Method,
                p.CreatedAt,
                p.ProcessedAt,
            })
            .OrderBy(r => r.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken);

        return rows.Select(r => new InternalPaymentReconciliationRecord(
            r.Id, r.OrderId, r.OrderNumber, r.ExternalPaymentId, r.Amount, r.Currency,
            r.Status, r.Method, r.CreatedAt, r.ProcessedAt)).ToList();
    }
}
