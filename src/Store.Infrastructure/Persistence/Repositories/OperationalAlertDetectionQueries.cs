using Microsoft.EntityFrameworkCore;
using Store.Application.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence.Repositories;

/// <summary>
/// Consultas de detecção da Central de Alertas (ADR-041), direto no DbContext.
/// Nota: <see cref="Order"/> não tem timestamp por status; usa-se <c>CreatedAt</c>
/// como proxy do "tempo em status" (suficiente para a v1; ver docs).
/// </summary>
internal sealed class OperationalAlertDetectionQueries : IOperationalAlertDetectionQueries
{
    // Acima deste número de tentativas, a criação de frete é considerada esgotada
    // (espelha o default de ResilienceOptions.ShipmentCreationMaxRetries).
    private const int ShipmentRetryExhaustedThreshold = 5;

    private readonly StoreDbContext _db;

    public OperationalAlertDetectionQueries(StoreDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<StuckOrderCandidate>> GetStuckOrdersAsync(
        DateTime awaitingPaymentBefore, DateTime processingBefore, DateTime manualReviewBefore,
        int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Orders.AsNoTracking()
            .Where(o =>
                (o.Status == OrderStatus.AwaitingPayment && o.CreatedAt < awaitingPaymentBefore)
                || (o.Status == OrderStatus.Preparing && o.CreatedAt < processingBefore)
                || (o.Status == OrderStatus.RequiresManualReview && o.CreatedAt < manualReviewBefore))
            .OrderBy(o => o.CreatedAt)
            .Take(batchSize)
            .Select(o => new { o.Id, o.OrderNumber, o.Status, o.CreatedAt })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return rows.Select(o => new StuckOrderCandidate(
            o.Id, o.OrderNumber, o.Status.ToString(), (int)(now - o.CreatedAt).TotalMinutes)).ToList();
    }

    public async Task<IReadOnlyList<PaidWithoutShipmentCandidate>> GetPaidWithoutShipmentAsync(
        DateTime paidBefore, int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Paid && o.CreatedAt < paidBefore
                && !_db.Shipments.Any(s => s.OrderId == o.Id))
            .OrderBy(o => o.CreatedAt)
            .Take(batchSize)
            .Select(o => new { o.Id, o.OrderNumber, o.CreatedAt })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return rows.Select(o => new PaidWithoutShipmentCandidate(
            o.Id, o.OrderNumber, (int)(now - o.CreatedAt).TotalMinutes)).ToList();
    }

    public async Task<IReadOnlyList<StuckPaymentCandidate>> GetReconciliationStuckAsync(
        DateTime before, int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.RequiresReconciliation && p.Status == PaymentStatus.Pending
                && p.ReconciliationRequestedAt != null && p.ReconciliationRequestedAt < before)
            .OrderBy(p => p.ReconciliationRequestedAt)
            .Take(batchSize)
            .Select(p => new { p.Id, p.OrderId, p.ReconciliationRequestedAt })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return rows.Select(p => new StuckPaymentCandidate(
            p.Id, p.OrderId, (int)(now - p.ReconciliationRequestedAt!.Value).TotalMinutes)).ToList();
    }

    public async Task<IReadOnlyList<StuckPaymentCandidate>> GetRefundPendingStuckAsync(
        DateTime before, int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.RefundPending
                && p.ProcessedAt != null && p.ProcessedAt < before)
            .OrderBy(p => p.ProcessedAt)
            .Take(batchSize)
            .Select(p => new { p.Id, p.OrderId, p.ProcessedAt })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return rows.Select(p => new StuckPaymentCandidate(
            p.Id, p.OrderId, (int)(now - p.ProcessedAt!.Value).TotalMinutes)).ToList();
    }

    public async Task<IReadOnlyList<FailedShipmentCandidate>> GetFailedShipmentsAsync(
        int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.Shipments.AsNoTracking()
            .Where(s => s.Status == ShipmentStatus.CreationFailed || s.Status == ShipmentStatus.RequiresManualReview)
            .OrderBy(s => s.UpdatedAt)
            .Take(batchSize)
            .Select(s => new { s.Id, s.OrderId, s.RetryCount, s.Status })
            .ToListAsync(cancellationToken);

        return rows.Select(s => new FailedShipmentCandidate(
            s.Id, s.OrderId, s.RetryCount,
            s.Status == ShipmentStatus.RequiresManualReview || s.RetryCount >= ShipmentRetryExhaustedThreshold)).ToList();
    }

    public async Task<IReadOnlyList<LowStockCandidate>> GetLowStockAsync(
        int threshold, int batchSize, CancellationToken cancellationToken) =>
        await _db.Products.AsNoTracking()
            .Where(p => !p.IsDeleted && p.IsActive && p.Stock <= threshold)
            .OrderBy(p => p.Stock)
            .Take(batchSize)
            .Select(p => new LowStockCandidate(p.Id, p.Name, p.Stock))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OpenIssueCandidate>> GetOpenIssuesAsync(
        int batchSize, CancellationToken cancellationToken) =>
        await _db.OrderOperationalIssues.AsNoTracking()
            .Where(i => i.Status == Store.Domain.Operations.OperationalIssueStatus.Open
                || i.Status == Store.Domain.Operations.OperationalIssueStatus.InProgress)
            .OrderByDescending(i => i.Severity)
            .ThenBy(i => i.CreatedAt)
            .Take(batchSize)
            .Select(i => new OpenIssueCandidate(
                i.Id, i.OrderId, i.IssueType, i.Severity, i.Description, i.PaymentId, i.ShipmentId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<EmailFailureCandidate>> GetEmailFailuresAsync(
        int minFailures, DateTime since, int batchSize, CancellationToken cancellationToken)
    {
        var rows = await _db.EmailLogs.AsNoTracking()
            .Where(l => l.Status == Store.Domain.Emails.EmailStatus.Failed && l.FailedAt != null && l.FailedAt >= since)
            .GroupBy(l => new { l.TemplateKey, l.CorrelationId })
            .Select(g => new
            {
                g.Key.TemplateKey,
                g.Key.CorrelationId,
                Count = g.Count(),
                LastError = g.Max(x => x.ErrorMessage),
            })
            .Where(g => g.Count >= minFailures)
            .OrderByDescending(g => g.Count)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        return rows.Select(g => new EmailFailureCandidate(
            g.TemplateKey, g.CorrelationId, g.Count, g.LastError)).ToList();
    }
}
