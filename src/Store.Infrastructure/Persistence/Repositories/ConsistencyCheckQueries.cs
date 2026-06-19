using Microsoft.EntityFrameworkCore;
using Store.Application.Operations;
using Store.Domain.Inventory;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

/// <summary>
/// Consultas de detecção do job de consistência (ADR-043), direto no DbContext.
/// Read-only; cobrem apenas os casos NÃO atendidos pelos jobs/detecções existentes.
/// </summary>
internal sealed class ConsistencyCheckQueries : IConsistencyCheckQueries
{
    private static readonly OrderStatus[] TerminalStatuses = { OrderStatus.Expired, OrderStatus.Canceled };

    private readonly StoreDbContext _db;

    public ConsistencyCheckQueries(StoreDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<OrphanReservationCandidate>> GetOrphanReservationOrdersAsync(
        int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.InventoryReservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Active)
            .Join(_db.Orders.AsNoTracking().Where(o => TerminalStatuses.Contains(o.Status)),
                r => r.OrderId, o => o.Id, (r, o) => new { o.Id, o.OrderNumber, o.Status })
            .Distinct()
            .OrderBy(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new OrphanReservationCandidate(x.Id, x.OrderNumber, x.Status)).ToList();
    }

    public async Task<IReadOnlyList<TerminalOrderPaymentCandidate>> GetTerminalOrdersWithApprovedPaymentAsync(
        int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Approved || p.Status == PaymentStatus.LateApproved)
            .Join(_db.Orders.AsNoTracking().Where(o => TerminalStatuses.Contains(o.Status)),
                p => p.OrderId, o => o.Id,
                (p, o) => new { o.Id, o.OrderNumber, OrderStatus = o.Status, PaymentId = p.Id, PaymentStatus = p.Status })
            .OrderBy(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => new TerminalOrderPaymentCandidate(x.Id, x.OrderNumber, x.OrderStatus, x.PaymentId, x.PaymentStatus))
            .ToList();
    }

    public async Task<IReadOnlyList<DuplicatePaymentCandidate>> GetDuplicateActivePaymentOrdersAsync(
        int batchSize, CancellationToken cancellationToken)
    {
        // "Ativo" = não terminal de falha (Refused/Canceled) — espelha UX_Payments_OrderId_Active (ADR-040).
        var groups = await _db.Payments.AsNoTracking()
            .Where(p => p.Status != PaymentStatus.Refused && p.Status != PaymentStatus.Canceled)
            .GroupBy(p => p.OrderId)
            .Where(g => g.Count() > 1)
            .Select(g => new { OrderId = g.Key, Count = g.Count() })
            .OrderBy(g => g.OrderId)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (groups.Count == 0) return Array.Empty<DuplicatePaymentCandidate>();

        var orderIds = groups.Select(g => g.OrderId).ToList();
        var numbers = await _db.Orders.AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.OrderNumber })
            .ToDictionaryAsync(o => o.Id, o => o.OrderNumber, cancellationToken);

        return groups
            .Select(g => new DuplicatePaymentCandidate(
                g.OrderId, numbers.TryGetValue(g.OrderId, out var n) ? n : g.OrderId.ToString(), g.Count))
            .ToList();
    }

    public async Task<IReadOnlyList<ManualReviewStaleCandidate>> GetManualReviewStaleOrdersAsync(
        DateTime createdBefore, int batchSize, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var rows = await _db.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.RequiresManualReview && o.CreatedAt < createdBefore)
            .OrderBy(o => o.CreatedAt)
            .Take(batchSize)
            .Select(o => new { o.Id, o.OrderNumber, o.CreatedAt })
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => new ManualReviewStaleCandidate(x.Id, x.OrderNumber, (int)(now - x.CreatedAt).TotalHours))
            .ToList();
    }

    public async Task<IReadOnlyList<MissingMovementCandidate>> GetConsumedReservationsWithoutMovementAsync(
        int batchSize, CancellationToken cancellationToken)
    {
        // Reservas consumidas (candidatas) + nome do produto.
        var consumed = await _db.InventoryReservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Consumed)
            .Join(_db.Orders.AsNoTracking(), r => r.OrderId, o => o.Id, (r, o) => new { r.OrderId, o.OrderNumber, r.ProductId })
            .Join(_db.Products.AsNoTracking(), x => x.ProductId, p => p.Id,
                (x, p) => new { x.OrderId, x.OrderNumber, x.ProductId, ProductName = p.Name })
            .OrderBy(x => x.OrderId)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (consumed.Count == 0) return Array.Empty<MissingMovementCandidate>();

        // DedupKey do consumo: "consume:{orderId:N}:{productId:N}" (InventoryMovementService).
        var keys = consumed.Select(c => $"consume:{c.OrderId:N}:{c.ProductId:N}").ToList();
        var existing = await _db.InventoryMovements.AsNoTracking()
            .Where(m => m.DedupKey != null && keys.Contains(m.DedupKey))
            .Select(m => m.DedupKey!)
            .ToListAsync(cancellationToken);
        var existingSet = existing.ToHashSet(StringComparer.Ordinal);

        return consumed
            .Where(c => !existingSet.Contains($"consume:{c.OrderId:N}:{c.ProductId:N}"))
            .Select(c => new MissingMovementCandidate(c.OrderId, c.OrderNumber, c.ProductId, c.ProductName))
            .ToList();
    }
}
