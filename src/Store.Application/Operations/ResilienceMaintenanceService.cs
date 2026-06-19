using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Application.Payments.Services;
using Store.Application.Shipping;
using Store.Domain.Operations;
using Store.Domain.Payments;
using Store.Domain.Shipping;

namespace Store.Application.Operations;

internal sealed class ResilienceMaintenanceService : IResilienceMaintenanceService
{
    private static readonly OperationalIssueType[] RefundIssueTypes =
    {
        OperationalIssueType.RefundFailed,
        OperationalIssueType.PaymentApprovedAfterCancellation,
        OperationalIssueType.PaymentApprovedAfterReservationExpired,
        OperationalIssueType.PaymentApprovedAfterOrderExpired,
        OperationalIssueType.StockUnavailableAfterLatePayment,
    };

    private static readonly ShipmentStatus[] RetryableShipmentStatuses =
    {
        ShipmentStatus.PendingCreation, ShipmentStatus.CreationFailed,
    };

    private readonly IOrderRepository _orders;
    private readonly IPaymentRepository _payments;
    private readonly IShipmentRepository _shipments;
    private readonly IOperationalIssueRepository _issues;
    private readonly IInventoryReservationService _reservations;
    private readonly IShipmentService _shipmentService;
    private readonly IPaymentRefundService _refundService;
    private readonly IPaymentApprovalService _approvalService;
    private readonly IPaymentGateway _gateway;
    private readonly IResilienceExecutor _resilience;
    private readonly IOperationalIssueService _issueService;
    private readonly Store.Application.FeatureFlags.IFeatureFlagService _featureFlags;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ResilienceOptions _options;
    private readonly ILogger<ResilienceMaintenanceService> _logger;

    public ResilienceMaintenanceService(
        IOrderRepository orders,
        IPaymentRepository payments,
        IShipmentRepository shipments,
        IOperationalIssueRepository issues,
        IInventoryReservationService reservations,
        IShipmentService shipmentService,
        IPaymentRefundService refundService,
        IPaymentApprovalService approvalService,
        IPaymentGateway gateway,
        IResilienceExecutor resilience,
        IOperationalIssueService issueService,
        Store.Application.FeatureFlags.IFeatureFlagService featureFlags,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IOptions<ResilienceOptions> options,
        ILogger<ResilienceMaintenanceService> logger)
    {
        _orders = orders;
        _payments = payments;
        _shipments = shipments;
        _issues = issues;
        _reservations = reservations;
        _shipmentService = shipmentService;
        _refundService = refundService;
        _approvalService = approvalService;
        _gateway = gateway;
        _resilience = resilience;
        _issueService = issueService;
        _featureFlags = featureFlags;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<int> ExpireAwaitingPaymentOrdersAsync(int batchSize, CancellationToken cancellationToken)
    {
        var cutoff = _clock.UtcNow.AddMinutes(-_options.OrderPaymentExpirationMinutes);
        var orders = await _orders.GetExpirableAwaitingPaymentAsync(cutoff, batchSize, cancellationToken);
        if (orders.Count == 0) return 0;

        foreach (var order in orders)
        {
            // Libera reservas ativas (devolve disponível) e expira o pedido.
            await _reservations.ReleaseReservationsAsync(order.Id, order.OrderNumber, cancellationToken);
            order.Expire();
            _orders.Update(order);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Resiliência: {Count} pedidos expirados por timeout de pagamento.", orders.Count);
        return orders.Count;
    }

    public async Task<int> RetryShipmentCreationsAsync(int batchSize, CancellationToken cancellationToken)
    {
        // KILL SWITCH (ADR-046): se a criação automática de envio está pausada, o Worker
        // NÃO insiste (skip operacional, não erro técnico). Os fretes pendentes aguardam.
        if (!await _featureFlags.IsEnabledAsync(
                Store.Application.FeatureFlags.FeatureFlagKeys.Shipping.AutomaticShipmentCreationEnabled, cancellationToken))
        {
            _logger.LogInformation("Retry de criação de frete pulado: criação automática desligada por feature flag.");
            return 0;
        }

        var shipments = await _shipments.GetByStatusesAsync(RetryableShipmentStatuses, batchSize, cancellationToken);
        var processed = 0;
        foreach (var shipment in shipments)
        {
            // RetryCreationAsync salva por conta própria e resolve a issue no sucesso.
            await _shipmentService.RetryCreationAsync(shipment.Id, cancellationToken);
            processed++;
        }
        if (processed > 0)
            _logger.LogInformation("Resiliência: {Count} fretes reprocessados.", processed);
        return processed;
    }

    public async Task<int> RetryFailedRefundsAsync(int batchSize, CancellationToken cancellationToken)
    {
        var processed = 0;
        foreach (var type in RefundIssueTypes)
        {
            var issues = await _issues.GetRetryableAsync(type, _options.RefundMaxRetries, batchSize, cancellationToken);
            foreach (var issue in issues)
            {
                var payment = await _payments.GetByOrderIdAsync(issue.OrderId, cancellationToken);
                if (payment is null) continue;

                if (payment.Status is not (PaymentStatus.RefundFailed or PaymentStatus.RefundPending
                    or PaymentStatus.LateApproved or PaymentStatus.Approved))
                {
                    // Pagamento já resolvido por outra via — fecha a issue.
                    if (payment.Status == PaymentStatus.Refunded && !issue.IsTerminal())
                    {
                        issue.Resolve("Estorno já concluído por outra via.", _clock.UtcNow);
                        _issues.Update(issue);
                    }
                    continue;
                }

                var ok = await _refundService.TryRefundAsync(payment, issue.OrderId, cancellationToken);
                if (ok)
                {
                    issue.Resolve("Estorno efetuado automaticamente em nova tentativa.", _clock.UtcNow);
                }
                else
                {
                    issue.RegisterRetry(_clock.UtcNow, payment.RefundFailureReason);
                    if (issue.RetryCount >= _options.RefundMaxRetries)
                    {
                        issue.Fail("Estorno automático esgotou as tentativas — revisão manual.", _clock.UtcNow);
                        if (payment.CanTransitionTo(PaymentStatus.RequiresManualReview))
                        {
                            payment.FlagForManualReview(_clock.UtcNow);
                            _payments.Update(payment);
                        }
                    }
                }
                _issues.Update(issue);
                processed++;
            }
        }

        if (processed > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Resiliência: {Count} estornos reprocessados.", processed);
        }
        return processed;
    }

    public async Task<int> ReconcilePendingPaymentsAsync(int batchSize, CancellationToken cancellationToken)
    {
        var payments = await _payments.GetReconciliationPendingAsync(batchSize, cancellationToken);
        if (payments.Count == 0) return 0;

        var processed = 0;
        foreach (var payment in payments)
        {
            // Defesa: só reconcilia o que ainda está pendente/sinalizado.
            if (payment.Status != PaymentStatus.Pending || !payment.RequiresReconciliation)
                continue;

            var idempotencyKey = $"payment:{payment.Id}";
            PaymentInquiryResult inquiry;
            try
            {
                inquiry = await _resilience.ExecuteAsync(
                    ResiliencePipelines.Payment,
                    "gateway-inquiry",
                    token => _gateway.GetPaymentStatusAsync(payment.OrderId, idempotencyKey, payment.ExternalPaymentId, token),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                // Provider ainda indisponível — tenta na próxima rodada (não recobra).
                _logger.LogWarning(ex,
                    "Reconciliação: provider indisponível para o pagamento {PaymentId} (pedido {OrderId}).",
                    payment.Id, payment.OrderId);
                continue;
            }

            var issue = await _issues.GetOpenByOrderAndTypeAsync(
                payment.OrderId, OperationalIssueType.PaymentReconciliationRequired, cancellationToken);

            switch (inquiry.Status)
            {
                case PaymentInquiryStatus.Approved:
                    // O provider confirma a cobrança: aprova pela MESMA regra do fluxo
                    // normal (consome reserva, paga pedido, cria frete) — sem recobrar.
                    await _approvalService.ApproveAsync(
                        new PaymentApprovalRequest(payment.Id, ExternalPaymentId: inquiry.TransactionId),
                        cancellationToken);
                    if (issue is not null && !issue.IsTerminal())
                        issue.Resolve("Cobrança confirmada na reconciliação.", _clock.UtcNow);
                    processed++;
                    break;

                case PaymentInquiryStatus.Refused:
                    payment.Refuse("Cobrança recusada pelo provider (reconciliação).", _clock.UtcNow);
                    _payments.Update(payment);
                    if (issue is not null && !issue.IsTerminal())
                        issue.Resolve("Cobrança recusada na reconciliação.", _clock.UtcNow);
                    processed++;
                    break;

                default: // Pending / Unknown — segue pendente; conta tentativa.
                    if (issue is not null && !issue.IsTerminal())
                    {
                        issue.RegisterRetry(_clock.UtcNow, "Provider ainda sem desfecho da cobrança.");
                        if (issue.RetryCount >= _options.RefundMaxRetries)
                            issue.Fail("Reconciliação esgotou as tentativas — revisão manual.", _clock.UtcNow);
                    }
                    break;
            }

            if (issue is not null) _issues.Update(issue);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        if (processed > 0)
            _logger.LogInformation("Resiliência: {Count} cobranças reconciliadas.", processed);
        return processed;
    }

    public async Task<int> DetectStuckOrdersAsync(int batchSize, CancellationToken cancellationToken)
    {
        var cutoff = _clock.UtcNow.AddHours(-_options.StuckOrderThresholdHours);
        var orders = await _orders.GetStuckAsync(cutoff, batchSize, cancellationToken);
        if (orders.Count == 0) return 0;

        foreach (var order in orders)
        {
            await _issueService.RaiseAsync(
                order.Id,
                OperationalIssueType.OrderStuck,
                OperationalIssueSeverity.Medium,
                $"Pedido #{order.OrderNumber} preso em '{order.Status}' há mais de {_options.StuckOrderThresholdHours}h.",
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogWarning("Resiliência: {Count} pedidos presos detectados.", orders.Count);
        return orders.Count;
    }
}
