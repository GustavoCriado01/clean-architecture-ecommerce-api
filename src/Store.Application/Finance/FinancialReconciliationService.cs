using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Operations;
using Store.Domain.Finance;
using Store.Domain.Operations;
using Store.Domain.Payments;
using Store.Domain.ValueObjects;

namespace Store.Application.Finance;

internal sealed class FinancialReconciliationService : IFinancialReconciliationService
{
    // Pagamentos internos que representam dinheiro efetivamente cobrado (entram no bruto).
    private static readonly HashSet<PaymentStatus> Recognized = new()
    {
        PaymentStatus.Approved, PaymentStatus.LateApproved, PaymentStatus.Refunded,
        PaymentStatus.RefundPending, PaymentStatus.RefundFailed,
    };

    // Status externos que representam captura de valor (entram no bruto do provider).
    private static readonly HashSet<ExternalPaymentStatus> ExternalCaptured = new()
    {
        ExternalPaymentStatus.Approved, ExternalPaymentStatus.Refunded, ExternalPaymentStatus.Chargeback,
    };

    private readonly IFinancialReconciliationRepository _repo;
    private readonly IEnumerable<IPaymentReconciliationProvider> _providers;
    private readonly IOperationalAlertService _alerts;
    private readonly IOperationalIssueService _issues;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly FinancialReconciliationOptions _options;
    private readonly ILogger<FinancialReconciliationService> _logger;

    public FinancialReconciliationService(
        IFinancialReconciliationRepository repo,
        IEnumerable<IPaymentReconciliationProvider> providers,
        IOperationalAlertService alerts,
        IOperationalIssueService issues,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<FinancialReconciliationOptions> options,
        ILogger<FinancialReconciliationService> logger)
    {
        _repo = repo;
        _providers = providers;
        _alerts = alerts;
        _issues = issues;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Guid> RunAsync(
        string? provider,
        DateTime periodStart,
        DateTime periodEnd,
        FinancialReconciliationTrigger trigger,
        Guid? adminUserId,
        CancellationToken cancellationToken)
    {
        var providerName = string.IsNullOrWhiteSpace(provider) ? _options.DefaultProvider : provider.Trim();
        var start = DateTime.SpecifyKind(periodStart, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc);
        var now = _clock.UtcNow;

        var run = FinancialReconciliationRun.Start(providerName, start, end, trigger, now, adminUserId);
        _repo.AddRun(run);

        var source = _providers.FirstOrDefault(p =>
            string.Equals(p.Provider, providerName, StringComparison.OrdinalIgnoreCase));
        if (source is null)
        {
            run.Fail($"Provider de reconciliação '{providerName}' não registrado.", now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("Reconciliação {RunId}: provider {Provider} ausente.", run.Id, providerName);
            return run.Id;
        }

        IReadOnlyList<ExternalPaymentReconciliationRecord> external;
        IReadOnlyList<InternalPaymentReconciliationRecord> internalPayments;
        try
        {
            internalPayments = await _repo.GetInternalPaymentsAsync(start, end, _options.MaxRecordsPerRun, cancellationToken);
            external = await source.GetPaymentsAsync(start, end, cancellationToken);
        }
        catch (Exception ex)
        {
            run.Fail($"Falha ao obter dados para reconciliação: {ex.Message}", now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogWarning(ex, "Reconciliação {RunId} falhou ao coletar dados.", run.Id);
            return run.Id;
        }

        var currency = run.Currency;
        var tolerance = _options.AmountTolerance;

        // --- Totais do provider (todo o extrato conta para o agregado) ---------
        decimal providerGross = 0, providerNet = 0, providerFees = 0, refunded = 0, chargeback = 0;
        foreach (var e in external)
        {
            if (ExternalCaptured.Contains(e.Status)) providerGross += e.GrossAmount;
            providerNet += e.NetAmount;
            providerFees += e.FeeAmount;
            refunded += e.RefundedAmount;
            chargeback += e.ChargebackAmount;
        }

        // --- Índices para casamento -------------------------------------------
        var extById = external
            .Where(e => !string.IsNullOrWhiteSpace(e.ExternalPaymentId))
            .GroupBy(e => e.ExternalPaymentId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var extByOrderRef = external
            .Where(e => !string.IsNullOrWhiteSpace(e.ExternalOrderReference))
            .GroupBy(e => e.ExternalOrderReference!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Duplicidade: mesmo id externo em >1 pagamento interno, ou >1 reconhecido por pedido.
        var dupExternalIds = internalPayments
            .Where(i => !string.IsNullOrWhiteSpace(i.ExternalPaymentId))
            .GroupBy(i => i.ExternalPaymentId!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dupOrderIds = internalPayments
            .Where(i => Recognized.Contains(i.Status))
            .GroupBy(i => i.OrderId).Where(g => g.Count() > 1).Select(g => g.Key)
            .ToHashSet();

        decimal internalGross = 0;
        var matchedExternalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var orderIds = new HashSet<Guid>();
        int matched = 0, divergent = 0, missingProvider = 0, missingInternally = 0;
        var items = new List<FinancialReconciliationItem>();

        // --- Lado interno ------------------------------------------------------
        foreach (var i in internalPayments)
        {
            orderIds.Add(i.OrderId);
            if (Recognized.Contains(i.Status)) internalGross += i.Amount;

            ExternalPaymentReconciliationRecord? ext = null;
            if (!string.IsNullOrWhiteSpace(i.ExternalPaymentId) && extById.TryGetValue(i.ExternalPaymentId!, out var byId))
                ext = byId;
            else if (extByOrderRef.TryGetValue(i.OrderNumber, out var byRef))
                ext = byRef;
            if (ext is not null) matchedExternalIds.Add(ext.ExternalPaymentId);

            var isDuplicate =
                (!string.IsNullOrWhiteSpace(i.ExternalPaymentId) && dupExternalIds.Contains(i.ExternalPaymentId!))
                || (Recognized.Contains(i.Status) && dupOrderIds.Contains(i.OrderId));

            var (type, severity) = Classify(i, ext, isDuplicate, tolerance, now);
            if (type == FinancialDivergenceType.None)
            {
                matched++;
                if (!_options.PersistMatchedItems) continue;
            }
            else
            {
                divergent++;
                if (type == FinancialDivergenceType.MissingInProvider) missingProvider++;
            }

            items.Add(BuildInternalItem(run.Id, providerName, currency, i, ext, type, severity, now));
        }

        // --- Lado externo sem correspondente interno (MissingInternally) -------
        foreach (var e in external)
        {
            if (matchedExternalIds.Contains(e.ExternalPaymentId)) continue;
            // Pendência/recusa externa sem interno não é divergência crítica.
            if (e.Status is ExternalPaymentStatus.Pending or ExternalPaymentStatus.Refused or ExternalPaymentStatus.Canceled)
                continue;

            divergent++;
            missingInternally++;
            items.Add(FinancialReconciliationItem.Create(
                run.Id, providerName, FinancialDivergenceType.MissingInternally, FinancialDivergenceSeverity.Critical,
                Money(currency, -e.GrossAmount), now,
                externalPaymentId: e.ExternalPaymentId,
                externalOrderReference: e.ExternalOrderReference,
                providerGrossAmount: Money(currency, e.GrossAmount),
                providerNetAmount: Money(currency, e.NetAmount),
                providerFeeAmount: Money(currency, e.FeeAmount),
                providerRefundAmount: Money(currency, e.RefundedAmount),
                chargebackAmount: Money(currency, e.ChargebackAmount),
                providerStatus: e.Status.ToString(),
                paymentMethod: e.PaymentMethod,
                metadataJson: e.MetadataJson));
        }

        foreach (var item in items) run.AddItem(item);

        var totals = new FinancialReconciliationTotals(
            Money(currency, internalGross),
            Money(currency, providerGross),
            Money(currency, providerNet),
            Money(currency, providerFees),
            Money(currency, refunded),
            Money(currency, chargeback),
            Money(currency, internalGross - providerGross),                 // diferença bruta
            Money(currency, internalGross - providerFees - providerNet));   // diferença líquida (taxa já considerada)
        var counters = new FinancialReconciliationCounters(
            orderIds.Count, internalPayments.Count, matched, divergent, missingProvider, missingInternally);

        run.Complete(totals, counters, now);

        await RaiseSignalsAsync(run, items, now, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Reconciliação {RunId} ({Provider}) concluída: {Divergent} divergência(s), status {Status}.",
            run.Id, providerName, divergent, run.Status);
        return run.Id;
    }

    // -- Classificação de UM pagamento interno contra o extrato externo --------
    private (FinancialDivergenceType Type, FinancialDivergenceSeverity Severity) Classify(
        InternalPaymentReconciliationRecord i,
        ExternalPaymentReconciliationRecord? ext,
        bool isDuplicate,
        decimal tolerance,
        DateTime now)
    {
        if (isDuplicate) return (FinancialDivergenceType.DuplicatePayment, FinancialDivergenceSeverity.Critical);

        var recognized = Recognized.Contains(i.Status);

        if (ext is null)
        {
            if (i.Status == PaymentStatus.Pending)
            {
                var age = now - i.CreatedAt;
                return age.TotalMinutes >= _options.PendingGraceMinutes
                    ? (FinancialDivergenceType.InternalPending, FinancialDivergenceSeverity.Warning)
                    : (FinancialDivergenceType.None, FinancialDivergenceSeverity.Info); // pendência recente não é erro
            }

            if (recognized)
            {
                var age = now - (i.ProcessedAt ?? i.CreatedAt);
                var sev = age.TotalMinutes >= _options.MissingInProviderCriticalMinutes
                    ? FinancialDivergenceSeverity.Critical
                    : FinancialDivergenceSeverity.Warning;
                return (FinancialDivergenceType.MissingInProvider, sev);
            }

            return (FinancialDivergenceType.None, FinancialDivergenceSeverity.Info); // refused/canceled sem provider é ok
        }

        if (ext.Status == ExternalPaymentStatus.Chargeback)
            return (FinancialDivergenceType.ChargebackDetected, FinancialDivergenceSeverity.Critical);

        // Provider aprovou mas internamente está pendente → dinheiro recebido não reconhecido.
        if (i.Status == PaymentStatus.Pending && ext.Status == ExternalPaymentStatus.Approved)
            return (FinancialDivergenceType.StatusMismatch, FinancialDivergenceSeverity.Critical);

        if (recognized && Math.Abs(i.Amount - ext.GrossAmount) > tolerance)
            return (FinancialDivergenceType.AmountMismatch, FinancialDivergenceSeverity.Warning);

        var internalRefunded = i.Status is PaymentStatus.Refunded or PaymentStatus.RefundPending;
        var externalRefunded = ext.Status == ExternalPaymentStatus.Refunded || ext.RefundedAmount > 0;
        if (internalRefunded != externalRefunded)
            return (FinancialDivergenceType.RefundMismatch, FinancialDivergenceSeverity.Warning);

        if (!StatusesCompatible(i.Status, ext.Status))
            return (FinancialDivergenceType.StatusMismatch, FinancialDivergenceSeverity.Warning);

        if (i.Status == PaymentStatus.LateApproved)
            return (FinancialDivergenceType.LateApproved, FinancialDivergenceSeverity.Info);

        return (FinancialDivergenceType.None, FinancialDivergenceSeverity.Info);
    }

    private static bool StatusesCompatible(PaymentStatus internalStatus, ExternalPaymentStatus externalStatus) =>
        externalStatus switch
        {
            ExternalPaymentStatus.Approved => internalStatus is PaymentStatus.Approved or PaymentStatus.LateApproved
                or PaymentStatus.RequiresManualReview or PaymentStatus.RefundPending or PaymentStatus.RefundFailed,
            ExternalPaymentStatus.Refunded => internalStatus is PaymentStatus.Refunded or PaymentStatus.RefundPending,
            ExternalPaymentStatus.Refused => internalStatus is PaymentStatus.Refused,
            ExternalPaymentStatus.Canceled => internalStatus is PaymentStatus.Canceled or PaymentStatus.Refused,
            ExternalPaymentStatus.Pending => internalStatus is PaymentStatus.Pending,
            _ => true,
        };

    private static FinancialReconciliationItem BuildInternalItem(
        Guid runId, string provider, string currency,
        InternalPaymentReconciliationRecord i, ExternalPaymentReconciliationRecord? ext,
        FinancialDivergenceType type, FinancialDivergenceSeverity severity, DateTime now)
    {
        var difference = ext is null
            ? Money(currency, i.Amount)
            : Money(currency, i.Amount - ext.GrossAmount);

        return FinancialReconciliationItem.Create(
            runId, provider, type, severity, difference, now,
            orderId: i.OrderId,
            paymentId: i.PaymentId,
            externalPaymentId: ext?.ExternalPaymentId ?? i.ExternalPaymentId,
            externalOrderReference: ext?.ExternalOrderReference ?? i.OrderNumber,
            internalAmount: Money(currency, i.Amount),
            providerGrossAmount: ext is null ? null : Money(currency, ext.GrossAmount),
            providerNetAmount: ext is null ? null : Money(currency, ext.NetAmount),
            providerFeeAmount: ext is null ? null : Money(currency, ext.FeeAmount),
            providerRefundAmount: ext is null ? null : Money(currency, ext.RefundedAmount),
            chargebackAmount: ext is null ? null : Money(currency, ext.ChargebackAmount),
            internalStatus: i.Status,
            providerStatus: ext?.Status.ToString(),
            paymentMethod: ext?.PaymentMethod ?? i.Method,
            metadataJson: ext?.MetadataJson);
    }

    // -- Alertas (divergência crítica) + issues (impacto operacional) ----------
    private async Task RaiseSignalsAsync(
        FinancialReconciliationRun run, IReadOnlyList<FinancialReconciliationItem> items,
        DateTime now, CancellationToken ct)
    {
        foreach (var item in items)
        {
            if (item.Severity == FinancialDivergenceSeverity.Critical)
            {
                var refKey = item.PaymentId?.ToString()
                    ?? item.ExternalPaymentId ?? item.ExternalOrderReference ?? item.Id.ToString();
                await _alerts.RaiseAsync(new OperationalAlertRequest(
                    OperationalAlertType.FinancialReconciliationDivergence,
                    OperationalAlertSeverity.Critical,
                    $"FinRecon:{item.DivergenceType}:{refKey}",
                    $"Divergência financeira: {item.DivergenceType}",
                    $"Divergência {item.DivergenceType} ({item.Provider}) detectada na reconciliação. Diferença: {item.DifferenceAmount.Amount:N2} {run.Currency}.",
                    "FinancialReconciliation",
                    EntityType: "FinancialReconciliationItem", EntityId: item.Id.ToString(),
                    OrderId: item.OrderId, PaymentId: item.PaymentId), ct);
            }

            // Issue operacional só quando impacta o fluxo do pedido e há pedido conhecido.
            if (item.OrderId is { } orderId && ImpactsOrderFlow(item.DivergenceType))
            {
                await _issues.RaiseAsync(
                    orderId,
                    OperationalIssueType.FinancialReconciliationDivergence,
                    MapIssueSeverity(item.Severity),
                    $"Divergência financeira ({item.DivergenceType}) detectada na reconciliação do período.",
                    ct,
                    paymentId: item.PaymentId);
            }
        }
    }

    private static bool ImpactsOrderFlow(FinancialDivergenceType type) => type is
        FinancialDivergenceType.MissingInProvider
        or FinancialDivergenceType.MissingInternally
        or FinancialDivergenceType.ChargebackDetected
        or FinancialDivergenceType.DuplicatePayment
        or FinancialDivergenceType.StatusMismatch
        or FinancialDivergenceType.RefundMismatch;

    private static OperationalIssueSeverity MapIssueSeverity(FinancialDivergenceSeverity severity) => severity switch
    {
        FinancialDivergenceSeverity.Critical => OperationalIssueSeverity.Critical,
        FinancialDivergenceSeverity.Warning => OperationalIssueSeverity.High,
        _ => OperationalIssueSeverity.Low,
    };

    private static Money Money(string currency, decimal amount) =>
        new(decimal.Round(amount, 2, MidpointRounding.AwayFromZero), currency);
}
