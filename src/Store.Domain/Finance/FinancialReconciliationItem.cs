using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;

namespace Store.Domain.Finance;

/// <summary>
/// Item de uma reconciliação financeira (ADR-042): um pagamento/pedido comparado entre
/// a fonte interna e a externa. Apenas itens que EXIGEM ATENÇÃO (divergências) são
/// persistidos — conciliados corretamente (<see cref="FinancialDivergenceType.None"/>)
/// entram só nos agregados do <see cref="FinancialReconciliationRun"/>.
///
/// Valores monetários seguem o padrão do domínio (<see cref="Money"/>/decimal). A taxa
/// é separada da divergência real: <c>Líquido = Bruto - Taxa</c> — taxa esperada NÃO é erro.
/// </summary>
public sealed class FinancialReconciliationItem : Entity
{
    public Guid RunId { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? PaymentId { get; private set; }

    public string Provider { get; private set; } = null!;
    public string? ExternalPaymentId { get; private set; }
    public string? ExternalOrderReference { get; private set; }

    // Valores comparados (podem ser nulos quando ausentes de um dos lados).
    public Money? InternalAmount { get; private set; }
    public Money? ProviderGrossAmount { get; private set; }
    public Money? ProviderNetAmount { get; private set; }
    public Money? ProviderFeeAmount { get; private set; }
    public Money? ProviderRefundAmount { get; private set; }
    public Money? ChargebackAmount { get; private set; }

    /// <summary>Diferença BRUTA (interno - provider). Positivo = recebemos menos do que vendemos.</summary>
    public Money DifferenceAmount { get; private set; } = null!;

    public PaymentStatus? InternalStatus { get; private set; }
    public string? ProviderStatus { get; private set; }
    public string? PaymentMethod { get; private set; }

    public FinancialDivergenceType DivergenceType { get; private set; }
    public FinancialDivergenceSeverity Severity { get; private set; }
    public FinancialReconciliationItemStatus Status { get; private set; }

    public DateTime? ReviewedAt { get; private set; }
    public Guid? ReviewedByAdminUserId { get; private set; }
    public string? ReviewNote { get; private set; }

    public string? MetadataJson { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private FinancialReconciliationItem() { }

    public static FinancialReconciliationItem Create(
        Guid runId,
        string provider,
        FinancialDivergenceType divergenceType,
        FinancialDivergenceSeverity severity,
        Money differenceAmount,
        DateTime now,
        Guid? orderId = null,
        Guid? paymentId = null,
        string? externalPaymentId = null,
        string? externalOrderReference = null,
        Money? internalAmount = null,
        Money? providerGrossAmount = null,
        Money? providerNetAmount = null,
        Money? providerFeeAmount = null,
        Money? providerRefundAmount = null,
        Money? chargebackAmount = null,
        PaymentStatus? internalStatus = null,
        string? providerStatus = null,
        string? paymentMethod = null,
        string? metadataJson = null)
    {
        if (runId == Guid.Empty) throw new DomainException("Run é obrigatório.");
        if (string.IsNullOrWhiteSpace(provider)) throw new DomainException("Provider é obrigatório.");
        if (differenceAmount is null) throw new DomainException("Diferença é obrigatória.");

        return new FinancialReconciliationItem
        {
            RunId = runId,
            Provider = provider.Trim(),
            DivergenceType = divergenceType,
            Severity = severity,
            Status = FinancialReconciliationItemStatus.Open,
            DifferenceAmount = differenceAmount,
            OrderId = orderId,
            PaymentId = paymentId,
            ExternalPaymentId = Clean(externalPaymentId),
            ExternalOrderReference = Clean(externalOrderReference),
            InternalAmount = internalAmount,
            ProviderGrossAmount = providerGrossAmount,
            ProviderNetAmount = providerNetAmount,
            ProviderFeeAmount = providerFeeAmount,
            ProviderRefundAmount = providerRefundAmount,
            ChargebackAmount = chargebackAmount,
            InternalStatus = internalStatus,
            ProviderStatus = Clean(providerStatus),
            PaymentMethod = Clean(paymentMethod),
            MetadataJson = metadataJson,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void MarkReviewed(Guid adminUserId, string? note, DateTime now)
    {
        EnsureNotTerminal();
        Status = FinancialReconciliationItemStatus.Reviewed;
        Stamp(adminUserId, note, now);
    }

    public void Ignore(Guid adminUserId, string? note, DateTime now)
    {
        EnsureNotTerminal();
        Status = FinancialReconciliationItemStatus.Ignored;
        Stamp(adminUserId, note, now);
    }

    public void Resolve(Guid adminUserId, string? note, DateTime now)
    {
        EnsureNotTerminal();
        Status = FinancialReconciliationItemStatus.Resolved;
        Stamp(adminUserId, note, now);
    }

    public bool IsTerminal() =>
        Status is FinancialReconciliationItemStatus.Ignored or FinancialReconciliationItemStatus.Resolved;

    private void EnsureNotTerminal()
    {
        if (IsTerminal())
            throw new DomainException($"Item em estado terminal ({Status}) não aceita novas ações.");
    }

    private void Stamp(Guid adminUserId, string? note, DateTime now)
    {
        ReviewedAt = now;
        ReviewedByAdminUserId = adminUserId;
        ReviewNote = Clean(note);
        UpdatedAt = now;
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
