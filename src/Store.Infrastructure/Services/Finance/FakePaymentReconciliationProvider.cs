using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Payments;
using Store.Infrastructure.Persistence;

namespace Store.Infrastructure.Services.Finance;

/// <summary>
/// Provider de reconciliação FAKE (ADR-042). Deriva o "extrato externo" dos pagamentos
/// internos capturados no período e aplica taxa configurável — assim, sem divergência
/// injetada, o fechamento bate (taxa esperada ≠ erro). Cenários (<c>Fake:Scenario</c>)
/// injetam divergências controladas para teste. NÃO acessa rede; substituível por um
/// provider real (Mercado Pago) sem mudar o motor.
/// </summary>
internal sealed class FakePaymentReconciliationProvider : IPaymentReconciliationProvider
{
    private static readonly PaymentStatus[] Captured =
    {
        PaymentStatus.Approved, PaymentStatus.LateApproved, PaymentStatus.Refunded,
        PaymentStatus.RefundPending, PaymentStatus.RefundFailed,
    };

    private readonly StoreDbContext _db;
    private readonly IOptions<FinancialReconciliationOptions> _options;

    public FakePaymentReconciliationProvider(StoreDbContext db, IOptions<FinancialReconciliationOptions> options)
    {
        _db = db;
        _options = options;
    }

    public string Provider => "Fake";

    public async Task<IReadOnlyList<ExternalPaymentReconciliationRecord>> GetPaymentsAsync(
        DateTime periodStart, DateTime periodEnd, CancellationToken cancellationToken)
    {
        var fake = _options.Value.Fake;

        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.CreatedAt >= periodStart && p.CreatedAt <= periodEnd && Captured.Contains(p.Status))
            .Join(_db.Orders.AsNoTracking(), p => p.OrderId, o => o.Id, (p, o) => new
            {
                p.Id,
                p.ExternalPaymentId,
                Amount = p.Amount.Amount,
                Currency = p.Amount.Currency,
                p.Status,
                p.Method,
                p.CreatedAt,
                p.ProcessedAt,
                o.OrderNumber,
            })
            .ToListAsync(cancellationToken);

        var records = new List<ExternalPaymentReconciliationRecord>(rows.Count);
        foreach (var r in rows)
        {
            var gross = r.Amount;
            var fee = decimal.Round(gross * fake.FeePercent + fake.FixedFee, 2, MidpointRounding.AwayFromZero);
            var isRefunded = r.Status == PaymentStatus.Refunded;
            records.Add(new ExternalPaymentReconciliationRecord(
                Provider,
                ExternalPaymentId: r.ExternalPaymentId ?? $"FAKE-EXT-{r.Id:N}",
                ExternalOrderReference: r.OrderNumber,
                GrossAmount: gross,
                NetAmount: gross - fee,
                FeeAmount: fee,
                RefundedAmount: isRefunded ? gross : 0m,
                ChargebackAmount: 0m,
                Status: MapStatus(r.Status),
                PaymentMethod: r.Method,
                ApprovedAt: r.ProcessedAt ?? r.CreatedAt,
                SettledAt: r.ProcessedAt,
                Currency: r.Currency));
        }

        ApplyScenario(fake.Scenario, records);
        return records;
    }

    public async Task<ExternalPaymentReconciliationRecord?> GetPaymentByExternalIdAsync(
        string externalPaymentId, CancellationToken cancellationToken)
    {
        var p = await _db.Payments.AsNoTracking()
            .Where(x => x.ExternalPaymentId == externalPaymentId)
            .Join(_db.Orders.AsNoTracking(), x => x.OrderId, o => o.Id, (x, o) => new
            {
                x.ExternalPaymentId, Amount = x.Amount.Amount, Currency = x.Amount.Currency,
                x.Status, x.Method, x.ProcessedAt, x.CreatedAt, o.OrderNumber,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (p is null) return null;

        var fake = _options.Value.Fake;
        var fee = decimal.Round(p.Amount * fake.FeePercent + fake.FixedFee, 2, MidpointRounding.AwayFromZero);
        return new ExternalPaymentReconciliationRecord(
            Provider, p.ExternalPaymentId!, p.OrderNumber, p.Amount, p.Amount - fee, fee,
            p.Status == PaymentStatus.Refunded ? p.Amount : 0m, 0m, MapStatus(p.Status),
            p.Method, p.ProcessedAt ?? p.CreatedAt, p.ProcessedAt, p.Currency);
    }

    // Injeta divergências controladas para teste (opera sobre a lista derivada).
    private static void ApplyScenario(string scenario, List<ExternalPaymentReconciliationRecord> records)
    {
        switch (scenario?.Trim().ToLowerInvariant())
        {
            case "missinginprovider" when records.Count > 0:
                records.RemoveAt(0); // some um pagamento → interno aprovado sem provider
                break;
            case "amountmismatch" when records.Count > 0:
                records[0] = records[0] with { GrossAmount = records[0].GrossAmount + 10m };
                break;
            case "chargeback" when records.Count > 0:
                records[0] = records[0] with
                {
                    Status = ExternalPaymentStatus.Chargeback,
                    ChargebackAmount = records[0].GrossAmount,
                };
                break;
            case "refund" when records.Count > 0:
                records[0] = records[0] with
                {
                    Status = ExternalPaymentStatus.Refunded,
                    RefundedAmount = records[0].GrossAmount,
                };
                break;
            case "missinginternally":
                records.Add(new ExternalPaymentReconciliationRecord(
                    "Fake", $"GHOST-{Guid.NewGuid():N}", $"GHOST-{Guid.NewGuid():N}",
                    100m, 95m, 5m, 0m, 0m, ExternalPaymentStatus.Approved, "credit_card",
                    DateTime.UtcNow, DateTime.UtcNow));
                break;
        }
    }

    private static ExternalPaymentStatus MapStatus(PaymentStatus status) => status switch
    {
        PaymentStatus.Approved => ExternalPaymentStatus.Approved,
        PaymentStatus.LateApproved => ExternalPaymentStatus.Approved,
        PaymentStatus.Refunded => ExternalPaymentStatus.Refunded,
        PaymentStatus.RefundPending => ExternalPaymentStatus.Approved,
        PaymentStatus.RefundFailed => ExternalPaymentStatus.Approved,
        PaymentStatus.Refused => ExternalPaymentStatus.Refused,
        PaymentStatus.Canceled => ExternalPaymentStatus.Canceled,
        _ => ExternalPaymentStatus.Pending,
    };
}
