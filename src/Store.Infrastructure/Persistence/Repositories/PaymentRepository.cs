using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class PaymentRepository : IPaymentRepository
{
    private readonly StoreDbContext _db;

    public PaymentRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Payment?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.Payments
            .Where(p => p.OrderId == orderId)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    // Ativo = não terminal de falha (ADR-040). Espelha o índice único parcial.
    public Task<Payment?> GetActiveByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.Payments
            .Where(p => p.OrderId == orderId
                && p.Status != PaymentStatus.Refused
                && p.Status != PaymentStatus.Canceled)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<Payment>> SearchAsync(
        PaymentFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.Payments.AsQueryable();

        if (filters.Status.HasValue)
            query = query.Where(p => p.Status == filters.Status.Value);

        if (filters.OrderId.HasValue)
            query = query.Where(p => p.OrderId == filters.OrderId.Value);

        if (!string.IsNullOrWhiteSpace(filters.OrderNumber))
        {
            var pattern = $"%{filters.OrderNumber.Trim()}%";
            query =
                from p in query
                join o in _db.Orders on p.OrderId equals o.Id
                where EF.Functions.ILike(o.OrderNumber, pattern)
                select p;
        }

        if (filters.DateFrom.HasValue)
        {
            var from = DateTime.SpecifyKind(filters.DateFrom.Value, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt >= from);
        }

        if (filters.DateTo.HasValue)
        {
            var to = DateTime.SpecifyKind(filters.DateTo.Value, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt <= to);
        }

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<Payment>(items, pagination.Page, pagination.Take, total);
    }

    public async Task<IReadOnlyList<Payment>> GetReconciliationPendingAsync(
        int batchSize,
        CancellationToken cancellationToken) =>
        await _db.Payments
            .Where(p => p.RequiresReconciliation && p.Status == PaymentStatus.Pending)
            .OrderBy(p => p.ReconciliationRequestedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public void Add(Payment payment) => _db.Payments.Add(payment);

    public void Update(Payment payment) => _db.Payments.Update(payment);
}
