using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Application.Operations;

internal sealed class OperationalAlertDetectionService : IOperationalAlertDetectionService
{
    private const string Source = "DetectionJob";

    private readonly IOperationalAlertDetectionQueries _queries;
    private readonly IOperationalAlertService _alerts;
    private readonly IOperationalAlertRepository _alertRepo;
    private readonly IOperationalIssueRepository _issues;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly OperationalAlertsOptions _options;
    private readonly ILogger<OperationalAlertDetectionService> _logger;

    public OperationalAlertDetectionService(
        IOperationalAlertDetectionQueries queries,
        IOperationalAlertService alerts,
        IOperationalAlertRepository alertRepo,
        IOperationalIssueRepository issues,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptions<OperationalAlertsOptions> options,
        ILogger<OperationalAlertDetectionService> logger)
    {
        _queries = queries;
        _alerts = alerts;
        _alertRepo = alertRepo;
        _issues = issues;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<int> DetectAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (!_options.Enabled) return 0;

        var now = _clock.UtcNow;
        var s = _options.OrderStuck;
        var processed = 0;

        // --- Pedidos travados por status -------------------------------------
        var stuck = await _queries.GetStuckOrdersAsync(
            now.AddMinutes(-s.AwaitingPaymentMinutes),
            now.AddHours(-s.ProcessingHours),
            now.AddMinutes(-s.RequiresManualReviewMinutes),
            batchSize, cancellationToken);
        foreach (var o in stuck)
        {
            var critical = o.Status == "RequiresManualReview";
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.OrderStuck,
                critical ? OperationalAlertSeverity.Critical : OperationalAlertSeverity.Warning,
                OperationalAlertKeys.OrderStuck(o.OrderId, o.Status),
                $"Pedido {o.OrderNumber} travado em {o.Status}",
                $"O pedido {o.OrderNumber} está em '{o.Status}' há ~{o.MinutesStuck} min.",
                Source, EntityType: "Order", EntityId: o.OrderId.ToString(), OrderId: o.OrderId),
                cancellationToken);
        }

        // --- Pago sem frete ---------------------------------------------------
        var noShip = await _queries.GetPaidWithoutShipmentAsync(
            now.AddMinutes(-s.PaidWithoutShipmentMinutes), batchSize, cancellationToken);
        foreach (var o in noShip)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.ShipmentCreationFailed,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.PaidWithoutShipment(o.OrderId),
                $"Pedido {o.OrderNumber} pago sem frete",
                $"O pedido {o.OrderNumber} está pago há ~{o.MinutesSincePaid} min sem frete criado.",
                Source, EntityType: "Order", EntityId: o.OrderId.ToString(), OrderId: o.OrderId),
                cancellationToken);
        }

        // --- Pagamento em reconciliação há muito tempo ------------------------
        var recon = await _queries.GetReconciliationStuckAsync(
            now.AddMinutes(-s.PaymentReconciliationMinutes), batchSize, cancellationToken);
        foreach (var p in recon)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.PaymentReconciliationRequired,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.PaymentReconciliation(p.PaymentId),
                "Pagamento em reconciliação",
                $"Pagamento {p.PaymentId} aguardando reconciliação há ~{p.MinutesStuck} min.",
                Source, EntityType: "Payment", EntityId: p.PaymentId.ToString(), OrderId: p.OrderId, PaymentId: p.PaymentId),
                cancellationToken);
        }

        // --- Estorno pendente há muito tempo ----------------------------------
        var refundPending = await _queries.GetRefundPendingStuckAsync(
            now.AddMinutes(-s.RefundPendingMinutes), batchSize, cancellationToken);
        foreach (var p in refundPending)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.RefundFailed,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.RefundPending(p.PaymentId),
                "Estorno pendente",
                $"Estorno do pagamento {p.PaymentId} pendente há ~{p.MinutesStuck} min.",
                Source, EntityType: "Payment", EntityId: p.PaymentId.ToString(), OrderId: p.OrderId, PaymentId: p.PaymentId),
                cancellationToken);
        }

        // --- Fretes em falha --------------------------------------------------
        var failedShipments = await _queries.GetFailedShipmentsAsync(batchSize, cancellationToken);
        foreach (var sh in failedShipments)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                sh.RetryExhausted ? OperationalAlertType.ShipmentRetryExhausted : OperationalAlertType.ShipmentCreationFailed,
                sh.RetryExhausted ? OperationalAlertSeverity.Critical : OperationalAlertSeverity.Warning,
                sh.RetryExhausted ? OperationalAlertKeys.ShipmentRetryExhausted(sh.OrderId) : OperationalAlertKeys.ShipmentCreationFailed(sh.OrderId),
                sh.RetryExhausted ? "Frete esgotou tentativas" : "Falha ao criar frete",
                $"Frete do pedido {sh.OrderId} falhou (tentativas: {sh.RetryCount}).",
                Source, EntityType: "Order", EntityId: sh.OrderId.ToString(), OrderId: sh.OrderId, ShipmentId: sh.ShipmentId),
                cancellationToken);
        }

        // --- Estoque baixo / zerado ------------------------------------------
        var lowStock = await _queries.GetLowStockAsync(_options.LowStockThreshold, batchSize, cancellationToken);
        foreach (var p in lowStock)
        {
            var outOfStock = p.Stock <= 0;
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                outOfStock ? OperationalAlertType.OutOfStock : OperationalAlertType.LowStock,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.LowStock(p.ProductId),
                outOfStock ? $"Produto sem estoque: {p.ProductName}" : $"Estoque baixo: {p.ProductName}",
                $"O produto '{p.ProductName}' está com estoque {p.Stock}.",
                Source, EntityType: "Product", EntityId: p.ProductId.ToString()),
                cancellationToken);
        }

        // --- Issues operacionais abertas (espelho 1:1) ------------------------
        var issues = await _queries.GetOpenIssuesAsync(batchSize, cancellationToken);
        foreach (var i in issues)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.OperationalIssueOpen,
                MapIssueSeverity(i.Severity),
                OperationalAlertKeys.OperationalIssueOpen(i.IssueId),
                $"Issue operacional aberta: {i.Type}",
                i.Description,
                "Issue", EntityType: "OperationalIssue", EntityId: i.IssueId.ToString(),
                OrderId: i.OrderId, PaymentId: i.PaymentId, ShipmentId: i.ShipmentId, OperationalIssueId: i.IssueId),
                cancellationToken);
        }

        // --- E-mails críticos falhando ---------------------------------------
        var emailFails = await _queries.GetEmailFailuresAsync(
            _options.EmailFailureThreshold, now.AddHours(-24), batchSize, cancellationToken);
        foreach (var e in emailFails)
        {
            processed += await SafeRaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.EmailDeliveryFailure,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.EmailDeliveryFailure(e.TemplateKey, e.EntityId),
                $"Falha de e-mail: {e.TemplateKey}",
                $"{e.FailureCount} falha(s) de envio do e-mail '{e.TemplateKey}' nas últimas 24h.",
                Source, EntityType: "EmailLog", EntityId: e.EntityId, LastError: e.LastError),
                cancellationToken);
        }

        // --- Auto-resolução: alerta-espelho de issue cuja issue já fechou ----
        var issueAlerts = await _alertRepo.GetActiveByTypeAsync(
            OperationalAlertType.OperationalIssueOpen, batchSize, cancellationToken);
        foreach (var alert in issueAlerts)
        {
            if (alert.OperationalIssueId is not { } issueId) continue;
            var issue = await _issues.GetByIdAsync(issueId, cancellationToken);
            if (issue is null || issue.IsTerminal())
            {
                alert.AutoResolve(now, "Issue vinculada resolvida/encerrada.");
                _alertRepo.Update(alert);
                try { await _unitOfWork.SaveChangesAsync(cancellationToken); processed++; }
                catch (Exception ex) { _unitOfWork.DiscardChanges(); _logger.LogWarning(ex, "Falha ao auto-resolver alerta {AlertId}.", alert.Id); }
            }
        }

        if (processed > 0)
            _logger.LogInformation("Central de alertas: {Count} alertas detectados/atualizados.", processed);
        return processed;
    }

    // Cada alerta é persistido individualmente: um item ruim (ou corrida na chave
    // única) não derruba o lote inteiro (ADR-041).
    private async Task<int> SafeRaiseAsync(OperationalAlertRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await _alerts.RaiseAsync(request, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return 1;
        }
        catch (Exception ex)
        {
            // Recupera o contexto (descarta o que falhou) para não contaminar os próximos itens.
            _unitOfWork.DiscardChanges();
            _logger.LogWarning(ex, "Falha ao emitir alerta {DedupKey} — ignorando este item.", request.DedupKey);
            return 0;
        }
    }

    public static OperationalAlertSeverity MapIssueSeverity(OperationalIssueSeverity severity) => severity switch
    {
        OperationalIssueSeverity.Low => OperationalAlertSeverity.Info,
        OperationalIssueSeverity.Critical => OperationalAlertSeverity.Critical,
        _ => OperationalAlertSeverity.Warning,
    };
}
