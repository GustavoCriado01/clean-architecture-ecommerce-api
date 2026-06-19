using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Finance;

/// <summary>
/// Execução de reconciliação financeira por período/provider (ADR-042) — o "fechamento".
/// Compara a fonte interna (pagamentos do e-commerce) com a externa (gateway) e guarda
/// os TOTAIS agregados + os <see cref="FinancialReconciliationItem"/> divergentes (apenas
/// os que exigem atenção; conciliados corretamente entram só nos agregados).
///
/// NÃO confundir com a reconciliação de cobrança incerta (ADR-039), que opera por
/// pagamento individual via job <c>reconcile-pending-payments</c>.
/// </summary>
public sealed class FinancialReconciliationRun : AggregateRoot
{
    private readonly List<FinancialReconciliationItem> _items = new();

    public string Provider { get; private set; } = null!;
    public DateTime PeriodStart { get; private set; }
    public DateTime PeriodEnd { get; private set; }
    public string Currency { get; private set; } = Money.DefaultCurrency;

    public FinancialReconciliationStatus Status { get; private set; }
    public FinancialReconciliationTrigger TriggeredBy { get; private set; }
    public Guid? StartedByAdminUserId { get; private set; }

    public DateTime StartedAt { get; private set; }
    public DateTime? FinishedAt { get; private set; }

    // Totais (Money). Preenchidos no Complete.
    public Money TotalInternalGrossAmount { get; private set; } = null!;
    public Money TotalProviderGrossAmount { get; private set; } = null!;
    public Money TotalProviderNetAmount { get; private set; } = null!;
    public Money TotalProviderFeesAmount { get; private set; } = null!;
    public Money TotalRefundedAmount { get; private set; } = null!;
    public Money TotalChargebackAmount { get; private set; } = null!;
    public Money GrossDifferenceAmount { get; private set; } = null!;
    public Money NetDifferenceAmount { get; private set; } = null!;

    // Contadores.
    public int TotalOrders { get; private set; }
    public int TotalPayments { get; private set; }
    public int TotalMatched { get; private set; }
    public int TotalDivergent { get; private set; }
    public int TotalMissingInProvider { get; private set; }
    public int TotalMissingInternally { get; private set; }

    public string? FailureReason { get; private set; }
    public string? MetadataJson { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<FinancialReconciliationItem> Items => _items.AsReadOnly();

    private FinancialReconciliationRun() { }

    /// <summary>Abre uma execução (estado <see cref="FinancialReconciliationStatus.Running"/>).</summary>
    public static FinancialReconciliationRun Start(
        string provider,
        DateTime periodStart,
        DateTime periodEnd,
        FinancialReconciliationTrigger triggeredBy,
        DateTime now,
        Guid? startedByAdminUserId = null,
        string currency = Money.DefaultCurrency)
    {
        if (string.IsNullOrWhiteSpace(provider)) throw new DomainException("Provider é obrigatório.");
        if (periodStart >= periodEnd) throw new DomainException("Período inválido: início deve ser anterior ao fim.");

        // EF owned Money não pode compartilhar a MESMA instância entre navegações — cada
        // total recebe um Money próprio (bug conhecido do projeto).
        return new FinancialReconciliationRun
        {
            Provider = provider.Trim(),
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Currency = currency,
            TriggeredBy = triggeredBy,
            StartedByAdminUserId = startedByAdminUserId,
            Status = FinancialReconciliationStatus.Running,
            StartedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            TotalInternalGrossAmount = Money.Zero(currency),
            TotalProviderGrossAmount = Money.Zero(currency),
            TotalProviderNetAmount = Money.Zero(currency),
            TotalProviderFeesAmount = Money.Zero(currency),
            TotalRefundedAmount = Money.Zero(currency),
            TotalChargebackAmount = Money.Zero(currency),
            GrossDifferenceAmount = Money.Zero(currency),
            NetDifferenceAmount = Money.Zero(currency),
        };
    }

    /// <summary>Adiciona um item divergente à execução (apenas itens que exigem atenção).</summary>
    public void AddItem(FinancialReconciliationItem item)
    {
        if (item is null) throw new DomainException("Item é obrigatório.");
        if (item.RunId != Id) throw new DomainException("Item pertence a outra execução.");
        _items.Add(item);
    }

    /// <summary>Conclui a execução com os totais e contadores calculados.</summary>
    public void Complete(FinancialReconciliationTotals totals, FinancialReconciliationCounters counters, DateTime now)
    {
        if (Status != FinancialReconciliationStatus.Running)
            throw new DomainException($"Só é possível concluir uma execução em andamento (atual: {Status}).");
        if (totals is null) throw new DomainException("Totais são obrigatórios.");
        if (counters is null) throw new DomainException("Contadores são obrigatórios.");

        TotalInternalGrossAmount = totals.TotalInternalGrossAmount;
        TotalProviderGrossAmount = totals.TotalProviderGrossAmount;
        TotalProviderNetAmount = totals.TotalProviderNetAmount;
        TotalProviderFeesAmount = totals.TotalProviderFeesAmount;
        TotalRefundedAmount = totals.TotalRefundedAmount;
        TotalChargebackAmount = totals.TotalChargebackAmount;
        GrossDifferenceAmount = totals.GrossDifferenceAmount;
        NetDifferenceAmount = totals.NetDifferenceAmount;

        TotalOrders = counters.TotalOrders;
        TotalPayments = counters.TotalPayments;
        TotalMatched = counters.TotalMatched;
        TotalDivergent = counters.TotalDivergent;
        TotalMissingInProvider = counters.TotalMissingInProvider;
        TotalMissingInternally = counters.TotalMissingInternally;

        Status = counters.TotalDivergent > 0
            ? FinancialReconciliationStatus.CompletedWithDivergences
            : FinancialReconciliationStatus.Completed;
        FinishedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Marca a execução como falha controlada (ex.: provider indisponível).</summary>
    public void Fail(string reason, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Motivo da falha é obrigatório.");
        Status = FinancialReconciliationStatus.Failed;
        var trimmed = reason.Trim();
        FailureReason = trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
        FinishedAt = now;
        UpdatedAt = now;
    }

    public bool HasCriticalDivergences =>
        _items.Exists(i => i.Severity == FinancialDivergenceSeverity.Critical);
}
