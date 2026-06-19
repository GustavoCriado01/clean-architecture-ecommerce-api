using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Domain.Operations;
using Store.Domain.Orders;

namespace Store.Application.Operations;

internal sealed class ConsistencyCheckService : IConsistencyCheckService
{
    private const string Source = "ConsistencyCheck";

    private readonly IResilienceMaintenanceService _maintenance;
    private readonly IInventoryReservationService _reservations;
    private readonly IConsistencyCheckQueries _queries;
    private readonly IOperationalAlertDetectionQueries _detectionQueries;
    private readonly IOperationalIssueRepository _issueRepo;
    private readonly IOperationalIssueService _issueService;
    private readonly IOperationalAlertRepository _alertRepo;
    private readonly IOperationalAlertService _alertService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ConsistencyCheckOptions _options;
    private readonly ILogger<ConsistencyCheckService> _logger;

    public ConsistencyCheckService(
        IResilienceMaintenanceService maintenance,
        IInventoryReservationService reservations,
        IConsistencyCheckQueries queries,
        IOperationalAlertDetectionQueries detectionQueries,
        IOperationalIssueRepository issueRepo,
        IOperationalIssueService issueService,
        IOperationalAlertRepository alertRepo,
        IOperationalAlertService alertService,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<ConsistencyCheckOptions> options,
        ILogger<ConsistencyCheckService> logger)
    {
        _maintenance = maintenance;
        _reservations = reservations;
        _queries = queries;
        _detectionQueries = detectionQueries;
        _issueRepo = issueRepo;
        _issueService = issueService;
        _alertRepo = alertRepo;
        _alertService = alertService;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ConsistencyCheckSummary> RunAsync(CancellationToken cancellationToken)
    {
        var summary = new ConsistencyCheckSummary { DryRun = _options.DryRun };

        if (!_options.Enabled)
        {
            _logger.LogInformation("ConsistencyCheck desabilitado por configuração — execução ignorada.");
            return summary;
        }

        var batch = _options.BatchSize;
        var dryRun = _options.DryRun;
        _logger.LogInformation(
            "ConsistencyCheck iniciado (runId={RunId}, dryRun={DryRun}, batch={Batch}).",
            summary.RunId, dryRun, batch);

        // === Fase A — catch-all idempotente (reexecuta rotinas rápidas) =======
        // Em DryRun não mutamos: as rotinas delegadas alteram estado diretamente.
        if (!dryRun)
        {
            await SafeAutoFixAsync("expire-awaiting-payment", summary, ConsistencyAction.AutoFixed, cancellationToken,
                () => _maintenance.ExpireAwaitingPaymentOrdersAsync(batch, cancellationToken));
            await SafeAutoFixAsync("expire-reservations", summary, ConsistencyAction.AutoFixed, cancellationToken,
                () => _reservations.ExpireReservationsAsync(batch, cancellationToken));
            if (_options.RetryShipmentsInDailyJob)
                await SafeAutoFixAsync("retry-shipments", summary, ConsistencyAction.RetryScheduled, cancellationToken,
                    () => _maintenance.RetryShipmentCreationsAsync(batch, cancellationToken));
            if (_options.RetryRefundsInDailyJob)
                await SafeAutoFixAsync("retry-refunds", summary, ConsistencyAction.RetryScheduled, cancellationToken,
                    () => _maintenance.RetryFailedRefundsAsync(batch, cancellationToken));
            if (_options.ReconcilePaymentsInDailyJob)
                await SafeAutoFixAsync("reconcile-payments", summary, ConsistencyAction.AutoFixed, cancellationToken,
                    () => _maintenance.ReconcilePendingPaymentsAsync(batch, cancellationToken));
        }
        else
        {
            _logger.LogInformation("ConsistencyCheck (dryRun): rotinas catch-all puladas (alterariam estado).");
        }

        // === Fase B — detecções de lacunas (mutam só fora do DryRun) ==========
        await DetectOrphanReservationsAsync(summary, dryRun, batch, cancellationToken);
        await DetectTerminalOrdersWithApprovedPaymentAsync(summary, dryRun, batch, cancellationToken);
        await DetectDuplicatePaymentsAsync(summary, dryRun, batch, cancellationToken);
        await DetectConsumedWithoutMovementAsync(summary, dryRun, batch, cancellationToken);
        await DetectManualReviewStaleAsync(summary, dryRun, batch, cancellationToken);
        await EnsureAlertsForOpenIssuesAsync(summary, dryRun, batch, cancellationToken);

        _logger.LogInformation(
            "ConsistencyCheck concluído (runId={RunId}, dryRun={DryRun}): scanned={Scanned}, autoFixed={AutoFixed}, " +
            "issues={Issues}, alerts={Alerts}, retries={Retries}, manualReview={Manual}, failed={Failed}.",
            summary.RunId, summary.DryRun, summary.Scanned, summary.AutoFixed, summary.IssuesCreated,
            summary.AlertsCreated, summary.RetryScheduled, summary.ManualReviewRequired, summary.Failed);
        return summary;
    }

    // -- Fase A: executa uma rotina idempotente e classifica o resultado -------
    private async Task SafeAutoFixAsync(
        string operation, ConsistencyCheckSummary summary, ConsistencyAction action,
        CancellationToken ct, Func<Task<int>> routine)
    {
        try
        {
            var count = await routine();
            if (action == ConsistencyAction.RetryScheduled) summary.RetryScheduled += count;
            else summary.AutoFixed += count;
            if (count > 0)
                _logger.LogInformation("ConsistencyCheck catch-all '{Operation}': {Count} item(ns).", operation, count);
        }
        catch (Exception ex)
        {
            summary.Failed++;
            _logger.LogError(ex, "ConsistencyCheck catch-all '{Operation}' falhou.", operation);
            await RaiseAutoFixFailureAlertAsync(operation, ex.Message, summary.RunId, ct);
        }
    }

    private async Task RaiseAutoFixFailureAlertAsync(string operation, string error, Guid runId, CancellationToken ct)
    {
        try
        {
            await _alertService.RaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.ConsistencyAutoFixFailure, OperationalAlertSeverity.Warning,
                OperationalAlertKeys.ConsistencyAutoFixFailure(operation),
                $"Falha em correção automática: {operation}",
                $"O job de consistência falhou ao executar '{operation}'. Será reavaliado na próxima execução.",
                Source, JobName: "DailyConsistencyCheck", LastError: error, CorrelationId: runId.ToString()), ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _unitOfWork.DiscardChanges();
            _logger.LogWarning(ex, "ConsistencyCheck: falha ao registrar alerta de auto-fix para '{Operation}'.", operation);
        }
    }

    // -- R2: reserva órfã em pedido terminal → liberar (auto-fix seguro) -------
    private async Task DetectOrphanReservationsAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var candidates = await _queries.GetOrphanReservationOrdersAsync(batch, ct);
        foreach (var c in candidates)
        {
            summary.Scanned++;
            if (summary.AutoFixed >= _options.MaxAutoFixPerRun)
            {
                _logger.LogWarning("ConsistencyCheck: teto MaxAutoFixPerRun atingido — demais correções adiadas.");
                break;
            }
            if (dryRun) { summary.Register(ConsistencyAction.AutoFixed); continue; }

            await SafeItemAsync(summary, ConsistencyAction.AutoFixed, "orphan-reservation", c.OrderId, ct, async () =>
            {
                await _reservations.ReleaseReservationsAsync(c.OrderId, c.OrderNumber, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- R10: pedido terminal com pagamento aprovado → issue (revisão manual) --
    private async Task DetectTerminalOrdersWithApprovedPaymentAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var candidates = await _queries.GetTerminalOrdersWithApprovedPaymentAsync(batch, ct);
        foreach (var c in candidates)
        {
            summary.Scanned++;
            var issueType = c.OrderStatus == OrderStatus.Canceled
                ? OperationalIssueType.PaymentApprovedAfterCancellation
                : OperationalIssueType.PaymentApprovedAfterOrderExpired;
            var description =
                $"Pedido #{c.OrderNumber} está {c.OrderStatus} com pagamento {c.PaymentStatus}. Não reabrir; avaliar estorno/revisão.";

            await SafeItemAsync(summary, ConsistencyAction.ManualReviewRequired, "terminal-approved-payment", c.OrderId, ct, async () =>
            {
                var created = await EnsureIssueAsync(c.OrderId, issueType, OperationalIssueSeverity.High, description,
                    summary.RunId, dryRun, ct, paymentId: c.PaymentId);
                if (created) summary.IssuesCreated++;
                if (!dryRun) await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- R11: pagamento aprovado duplicado → issue + alerta crítico ------------
    private async Task DetectDuplicatePaymentsAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var candidates = await _queries.GetDuplicateActivePaymentOrdersAsync(batch, ct);
        foreach (var c in candidates)
        {
            summary.Scanned++;
            var description = $"Pedido #{c.OrderNumber} tem {c.ActivePaymentCount} pagamentos ativos — revisão manual (não corrigir automaticamente).";

            await SafeItemAsync(summary, ConsistencyAction.ManualReviewRequired, "duplicate-payment", c.OrderId, ct, async () =>
            {
                var issueCreated = await EnsureIssueAsync(c.OrderId, OperationalIssueType.FinancialReconciliationDivergence,
                    OperationalIssueSeverity.Critical, description, summary.RunId, dryRun, ct);
                if (issueCreated) summary.IssuesCreated++;

                var alertCreated = await EnsureAlertAsync(new OperationalAlertRequest(
                    OperationalAlertType.FinancialReconciliationDivergence, OperationalAlertSeverity.Critical,
                    OperationalAlertKeys.DuplicateApprovedPayment(c.OrderId),
                    "Pagamento aprovado duplicado", description, Source,
                    EntityType: "Order", EntityId: c.OrderId.ToString(), OrderId: c.OrderId,
                    CorrelationId: summary.RunId.ToString()), dryRun, ct);
                if (alertCreated) summary.AlertsCreated++;

                if (!dryRun) await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- R12: reserva consumida sem movimento → issue + alerta (sem corrigir) --
    private async Task DetectConsumedWithoutMovementAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var candidates = await _queries.GetConsumedReservationsWithoutMovementAsync(batch, ct);
        foreach (var c in candidates)
        {
            summary.Scanned++;
            var description =
                $"Reserva consumida do produto '{c.ProductName}' no pedido #{c.OrderNumber} sem InventoryMovement de consumo. " +
                "Correção retroativa de estoque exige revisão manual (livro-razão).";

            await SafeItemAsync(summary, ConsistencyAction.ManualReviewRequired, "missing-consume-movement", c.OrderId, ct, async () =>
            {
                var issueCreated = await EnsureIssueAsync(c.OrderId, OperationalIssueType.FinancialReconciliationDivergence,
                    OperationalIssueSeverity.High, description, summary.RunId, dryRun, ct);
                if (issueCreated) summary.IssuesCreated++;

                var alertCreated = await EnsureAlertAsync(new OperationalAlertRequest(
                    OperationalAlertType.FinancialReconciliationDivergence, OperationalAlertSeverity.Warning,
                    OperationalAlertKeys.MissingConsumeMovement(c.OrderId, c.ProductId),
                    "Movimento de estoque ausente", description, Source,
                    EntityType: "Inventory", EntityId: c.ProductId.ToString(), OrderId: c.OrderId,
                    CorrelationId: summary.RunId.ToString()), dryRun, ct);
                if (alertCreated) summary.AlertsCreated++;

                if (!dryRun) await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- R15: pedido parado em RequiresManualReview → alerta de acompanhamento --
    private async Task DetectManualReviewStaleAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var before = _clock.UtcNow.AddHours(-_options.RequiresManualReviewHours);
        var candidates = await _queries.GetManualReviewStaleOrdersAsync(before, batch, ct);
        foreach (var c in candidates)
        {
            summary.Scanned++;
            await SafeItemAsync(summary, ConsistencyAction.AlertCreated, "manual-review-stale", c.OrderId, ct, async () =>
            {
                var alertCreated = await EnsureAlertAsync(new OperationalAlertRequest(
                    OperationalAlertType.OrderStuck, OperationalAlertSeverity.Warning,
                    OperationalAlertKeys.ManualReviewStale(c.OrderId),
                    $"Pedido #{c.OrderNumber} em revisão manual há ~{c.HoursStuck}h",
                    $"O pedido #{c.OrderNumber} está em RequiresManualReview há ~{c.HoursStuck}h sem desfecho.",
                    Source, EntityType: "Order", EntityId: c.OrderId.ToString(), OrderId: c.OrderId,
                    CorrelationId: summary.RunId.ToString()), dryRun, ct);
                if (alertCreated) summary.AlertsCreated++;
                if (!dryRun) await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- R13/R14: garante alerta ativo para toda issue aberta ------------------
    private async Task EnsureAlertsForOpenIssuesAsync(
        ConsistencyCheckSummary summary, bool dryRun, int batch, CancellationToken ct)
    {
        var openIssues = await _detectionQueries.GetOpenIssuesAsync(batch, ct);
        foreach (var i in openIssues)
        {
            var key = OperationalAlertKeys.OperationalIssueOpen(i.IssueId);
            var existing = await _alertRepo.GetActiveByDedupKeyAsync(key, ct);
            if (existing is not null) continue; // alerta já existe (em geral criado pelo mirror)

            summary.Scanned++;
            await SafeItemAsync(summary, ConsistencyAction.AlertCreated, "issue-without-alert", i.OrderId, ct, async () =>
            {
                var alertCreated = await EnsureAlertAsync(new OperationalAlertRequest(
                    OperationalAlertType.OperationalIssueOpen, MapIssueSeverity(i.Severity), key,
                    $"Issue operacional aberta: {i.Type}", i.Description, Source,
                    EntityType: "OperationalIssue", EntityId: i.IssueId.ToString(),
                    OrderId: i.OrderId, PaymentId: i.PaymentId, ShipmentId: i.ShipmentId, OperationalIssueId: i.IssueId,
                    CorrelationId: summary.RunId.ToString()), dryRun, ct);
                if (alertCreated) summary.AlertsCreated++;
                if (!dryRun) await _unitOfWork.SaveChangesAsync(ct);
            });
        }
    }

    // -- Helpers ---------------------------------------------------------------

    // Cada item é isolado: falha de um não derruba o lote (DiscardChanges + log).
    private async Task SafeItemAsync(
        ConsistencyCheckSummary summary, ConsistencyAction action, string rule, Guid orderId,
        CancellationToken ct, Func<Task> work)
    {
        try
        {
            await work();
            summary.Register(action);
        }
        catch (Exception ex)
        {
            _unitOfWork.DiscardChanges();
            summary.Failed++;
            _logger.LogWarning(ex, "ConsistencyCheck regra '{Rule}' falhou no pedido {OrderId} — item ignorado.", rule, orderId);
        }
    }

    private async Task<bool> EnsureIssueAsync(
        Guid orderId, OperationalIssueType type, OperationalIssueSeverity severity, string description,
        Guid runId, bool dryRun, CancellationToken ct, Guid? paymentId = null)
    {
        var existing = await _issueRepo.GetOpenByOrderAndTypeAsync(orderId, type, ct);
        if (existing is not null) return false;
        if (dryRun) return true;

        await _issueService.RaiseAsync(orderId, type, severity, description, ct,
            paymentId: paymentId, metadataJson: Metadata(runId), correlationId: runId.ToString());
        return true;
    }

    private async Task<bool> EnsureAlertAsync(OperationalAlertRequest request, bool dryRun, CancellationToken ct)
    {
        var existing = await _alertRepo.GetActiveByDedupKeyAsync(request.DedupKey, ct);
        if (existing is not null) return false;
        if (dryRun) return true;

        await _alertService.RaiseAsync(request, ct);
        return true;
    }

    private static string Metadata(Guid runId) => $"{{\"source\":\"{Source}\",\"runId\":\"{runId}\"}}";

    private static OperationalAlertSeverity MapIssueSeverity(OperationalIssueSeverity severity) => severity switch
    {
        OperationalIssueSeverity.Low => OperationalAlertSeverity.Info,
        OperationalIssueSeverity.Critical => OperationalAlertSeverity.Critical,
        _ => OperationalAlertSeverity.Warning,
    };
}
