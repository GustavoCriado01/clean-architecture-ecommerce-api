using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Inventory;
using Store.Application.Observability;
using Store.Application.Operations;
using Store.Application.Shipping;
using Store.Domain.Operations;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Application.Payments.Services;

internal sealed class PaymentApprovalService : IPaymentApprovalService
{
    private readonly IPaymentRepository _payments;
    private readonly IOrderRepository _orders;
    private readonly IInventoryReservationService _reservations;
    private readonly IOperationalIssueService _issueService;
    private readonly IPaymentRefundService _refundService;
    private readonly IShipmentService _shipmentService;
    private readonly Store.Application.FeatureFlags.IFeatureFlagService _featureFlags;
    private readonly IIdempotencyGuard _idempotency;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ResilienceOptions _options;
    private readonly ILogger<PaymentApprovalService> _logger;

    public PaymentApprovalService(
        IPaymentRepository payments,
        IOrderRepository orders,
        IInventoryReservationService reservations,
        IOperationalIssueService issueService,
        IPaymentRefundService refundService,
        IShipmentService shipmentService,
        Store.Application.FeatureFlags.IFeatureFlagService featureFlags,
        IIdempotencyGuard idempotency,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IOptions<ResilienceOptions> options,
        ILogger<PaymentApprovalService> logger)
    {
        _payments = payments;
        _orders = orders;
        _reservations = reservations;
        _issueService = issueService;
        _refundService = refundService;
        _shipmentService = shipmentService;
        _featureFlags = featureFlags;
        _idempotency = idempotency;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ApproveAsync(PaymentApprovalRequest request, CancellationToken cancellationToken)
    {
        var hasEventId = !string.IsNullOrWhiteSpace(request.Provider) && !string.IsNullOrWhiteSpace(request.ProviderEventId);

        // 1) Idempotência: webhook duplicado é no-op (ADR-036).
        if (hasEventId && await _idempotency.HasProcessedAsync(request.Provider!, request.ProviderEventId!, cancellationToken))
        {
            _logger.LogEvent(LogEvents.WebhookDuplicate, "Evento de pagamento duplicado — ignorado (idempotente).",
                new Dictionary<string, object?>
                {
                    [LogFields.ProviderName] = request.Provider,
                    [LogFields.ProviderEventId] = request.ProviderEventId,
                    [LogFields.ProcessedExternalEventId] = request.ProviderEventId,
                    [LogFields.PaymentId] = request.PaymentId,
                });
            return;
        }

        var payment = await _payments.GetByIdAsync(request.PaymentId, cancellationToken)
            ?? throw new NotFoundException(nameof(Payment), request.PaymentId);

        if (!string.IsNullOrWhiteSpace(request.ExternalPaymentId))
            payment.SetExternalPaymentId(request.ExternalPaymentId!);

        var order = await _orders.GetByIdAsync(payment.OrderId, cancellationToken);

        // 2) Pagamento não está mais Pending: evento duplicado ou fora de ordem.
        if (payment.Status != PaymentStatus.Pending)
        {
            await HandleNonPendingAsync(payment, order, request, hasEventId, cancellationToken);
            return;
        }

        // 3) Elegibilidade do caminho feliz: pedido pode ir a Paid E há reserva ativa.
        var orderEligible = order is not null && order.CanTransitionTo(OrderStatus.Paid);
        var hasReservation = order is not null && await _reservations.HasActiveReservationsAsync(order.Id, cancellationToken);

        if (orderEligible && hasReservation)
        {
            await ApproveHappyPathAsync(payment, order!, request, hasEventId, cancellationToken);
        }
        else
        {
            await ApproveLatePathAsync(payment, order, hasReservation, request, hasEventId, cancellationToken);
        }
    }

    private async Task ApproveHappyPathAsync(
        Payment payment, Order order, PaymentApprovalRequest request, bool hasEventId, CancellationToken ct)
    {
        // Consome a reserva (baixa o estoque físico) — corrige a divergência em que
        // o cartão aprovado não consumia reserva (achado #1 do audit / ADR-034).
        await _reservations.ConsumeReservationsAsync(order.Id, ct);

        payment.Approve(_clock.UtcNow);
        order.MarkAsPaid();

        _payments.Update(payment);
        _orders.Update(order);

        if (hasEventId)
            _idempotency.MarkProcessed(
                request.Provider!, request.ProviderEventId!, request.EventType ?? "payment.approved",
                orderId: order.Id, paymentId: payment.Id);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogEvent(LogEvents.PaymentApproved, "Pagamento aprovado e pedido pago.",
            new Dictionary<string, object?>
            {
                [LogFields.PaymentId] = payment.Id,
                [LogFields.OrderId] = order.Id,
                [LogFields.OrderNumber] = order.OrderNumber,
                [LogFields.ExternalPaymentId] = request.ProviderEventId,
                [LogFields.ProviderName] = request.Provider,
            });

        // KILL SWITCH (ADR-046): criação automática de envio pode estar pausada por
        // configuração operacional. Nesse caso NÃO tentamos criar o frete (não é erro
        // técnico) — registramos uma issue informativa para o pedido aguardar ação manual.
        var autoShipmentEnabled = await _featureFlags.IsEnabledAsync(
            Store.Application.FeatureFlags.FeatureFlagKeys.Shipping.AutomaticShipmentCreationEnabled, ct);
        if (!autoShipmentEnabled)
        {
            await _issueService.RaiseAsync(
                order.Id,
                OperationalIssueType.AutomaticShipmentDisabled,
                OperationalIssueSeverity.Low,
                "Envio automático está desativado por configuração operacional. Este pedido aguardará ação manual.",
                ct);
            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Automatic shipment creation disabled by feature flag — order {OrderId} awaits manual action.", order.Id);
            return;
        }

        // Cria o frete em transação separada: uma falha de frete NÃO desfaz o
        // pagamento (o pedido permanece pago e o frete entra em retry/issue).
        await _shipmentService.CreateForPaidOrderAsync(order.Id, ct);
    }

    private async Task ApproveLatePathAsync(
        Payment payment, Order? order, bool hasReservation, PaymentApprovalRequest request, bool hasEventId, CancellationToken ct)
    {
        // DECISÃO CENTRAL (ADR-034): NÃO reabrir o pedido, NÃO consumir estoque,
        // NÃO criar frete. Aprova tardiamente, registra a inconsistência e tenta
        // estornar automaticamente (se habilitado); senão, revisão manual.
        payment.ApproveLate(_clock.UtcNow);
        _payments.Update(payment);

        var (type, description) = ClassifyLateApproval(order, hasReservation);

        var issue = await _issueService.RaiseAsync(
            payment.OrderId, type, OperationalIssueSeverity.High, description, ct, paymentId: payment.Id);

        if (_options.AutoRefundEnabled)
        {
            var refunded = await _refundService.TryRefundAsync(payment, payment.OrderId, ct);
            if (refunded)
                issue.Resolve("Estorno automático efetuado para a aprovação tardia.", _clock.UtcNow);
            else
                issue.RegisterRetry(_clock.UtcNow, payment.RefundFailureReason);
        }
        else
        {
            payment.FlagForManualReview(_clock.UtcNow);
            _payments.Update(payment);
        }

        if (hasEventId)
            _idempotency.MarkProcessed(
                request.Provider!, request.ProviderEventId!, request.EventType ?? "payment.approved",
                orderId: payment.OrderId, paymentId: payment.Id);

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Pagamento {PaymentId} aprovado TARDIAMENTE para o pedido {OrderId} (tipo={Type}).",
            payment.Id, payment.OrderId, type);
    }

    private async Task HandleNonPendingAsync(
        Payment payment, Order? order, PaymentApprovalRequest request, bool hasEventId, CancellationToken ct)
    {
        // Já aprovado/late/refunded: aprovação repetida é benigna → idempotente.
        if (payment.Status is PaymentStatus.Approved or PaymentStatus.LateApproved
            or PaymentStatus.RefundPending or PaymentStatus.Refunded)
        {
            _logger.LogInformation(
                "Aprovação ignorada: pagamento {PaymentId} já está em {Status} (idempotente).",
                payment.Id, payment.Status);
        }
        else
        {
            // Recusado/cancelado recebendo aprovação depois: evento fora de ordem.
            await _issueService.RaiseAsync(
                payment.OrderId,
                OperationalIssueType.PaymentWebhookOutOfOrder,
                OperationalIssueSeverity.Medium,
                $"Aprovação recebida para pagamento em status terminal '{payment.Status}'. Evento ignorado; requer verificação.",
                ct,
                paymentId: payment.Id);
        }

        if (hasEventId)
            _idempotency.MarkProcessed(
                request.Provider!, request.ProviderEventId!, request.EventType ?? "payment.approved",
                orderId: payment.OrderId, paymentId: payment.Id);

        await _unitOfWork.SaveChangesAsync(ct);
    }

    private static (OperationalIssueType Type, string Description) ClassifyLateApproval(Order? order, bool hasReservation)
    {
        if (order is null)
            return (OperationalIssueType.UnknownExternalEvent, "Pagamento aprovado sem pedido interno correspondente.");

        return order.Status switch
        {
            OrderStatus.Canceled => (OperationalIssueType.PaymentApprovedAfterCancellation,
                "Pagamento aprovado depois de o pedido ter sido cancelado. Pedido NÃO reaberto."),
            OrderStatus.Expired => (OperationalIssueType.PaymentApprovedAfterOrderExpired,
                "Pagamento aprovado depois de o pedido ter expirado. Pedido NÃO reaberto."),
            OrderStatus.AwaitingPayment when !hasReservation => (OperationalIssueType.PaymentApprovedAfterReservationExpired,
                "Pagamento aprovado depois de a reserva de estoque ter expirado. Estoque NÃO consumido."),
            _ => (OperationalIssueType.InvalidStatusTransition,
                $"Pagamento aprovado com o pedido em status '{order.Status}', incompatível com aprovação. Requer verificação."),
        };
    }
}
