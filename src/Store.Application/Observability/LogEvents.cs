namespace Store.Application.Observability;

/// <summary>
/// Nomes estáveis de evento de log (ADR-049), emitidos na propriedade <c>EventName</c>.
/// São identificadores legíveis por máquina (namespaced) para busca/diagnóstico — sem
/// depender do texto da mensagem. Primeira leva: checkout/pedido/pagamento/webhook/
/// frete/estoque/jobs. Demais (e-mail/LGPD/flags/issues-alerts) chegam na 2ª leva.
/// </summary>
public static class LogEvents
{
    // ---- Checkout ----
    public const string CheckoutStarted = "checkout.started";
    public const string CheckoutCartValidated = "checkout.cart_validated";
    public const string CheckoutStockReserved = "checkout.stock_reserved";
    public const string CheckoutShippingCalculated = "checkout.shipping_calculated";
    public const string CheckoutCouponApplied = "checkout.coupon_applied";
    public const string CheckoutBlocked = "checkout.blocked";
    public const string CheckoutOrderCreated = "checkout.order_created";
    public const string CheckoutIdempotencyHit = "checkout.idempotency_hit";
    public const string CheckoutIdempotencyInProgress = "checkout.idempotency_in_progress";
    public const string CheckoutFailed = "checkout.failed";

    // ---- Pedido ----
    public const string OrderStatusChanged = "order.status_changed";
    public const string OrderInvalidTransition = "order.invalid_transition";
    public const string OrderCanceled = "order.canceled";

    // ---- Pagamento ----
    public const string PaymentCreated = "payment.created";
    public const string PaymentApproved = "payment.approved";
    public const string PaymentDeclined = "payment.declined";
    public const string PaymentLateIgnored = "payment.late_ignored";
    public const string PaymentDuplicateBlocked = "payment.duplicate_blocked";
    public const string RefundStarted = "refund.started";
    public const string RefundConfirmed = "refund.confirmed";
    public const string RefundFailed = "refund.failed";

    // ---- Webhook ----
    public const string WebhookReceived = "webhook.received";
    public const string WebhookDuplicate = "webhook.duplicate";
    public const string WebhookProcessed = "webhook.processed";
    public const string WebhookIgnored = "webhook.ignored";
    public const string WebhookFailed = "webhook.failed";

    // ---- Estoque ----
    public const string InventoryReserved = "inventory.reserved";
    public const string InventoryConsumed = "inventory.consumed";
    public const string InventoryReleased = "inventory.released";
    public const string InventoryAdjusted = "inventory.adjusted";
    public const string InventoryInsufficient = "inventory.insufficient";
    public const string InventoryMovementDeduplicated = "inventory.movement_deduplicated";

    // ---- Frete / Shipment ----
    public const string ShippingQuoteStarted = "shipping.quote_started";
    public const string ShippingQuoted = "shipping.quoted";
    public const string ShippingFallbackUsed = "shipping.fallback_used";
    public const string ShippingProviderDisabled = "shipping.provider_disabled";
    public const string ShipmentCreated = "shipment.created";
    public const string ShipmentCreationFailed = "shipment.creation_failed";
    public const string ShipmentRetryScheduled = "shipment.retry_scheduled";

    // ---- Provider externo (genérico) ----
    public const string ProviderCallStarted = "provider.call_started";
    public const string ProviderCallSucceeded = "provider.call_succeeded";
    public const string ProviderCallFailed = "provider.call_failed";

    // ---- Jobs / Worker ----
    public const string JobStarted = "job.started";
    public const string JobCompleted = "job.completed";
    public const string JobFailed = "job.failed";
    public const string JobSkippedByFlag = "job.skipped_flag";

    // ---- Reservados para a 2ª leva (documentados desde já) ----
    public const string EmailEnqueued = "email.enqueued";
    public const string EmailSkippedByFlag = "email.skipped_flag";
    public const string EmailSkippedByLgpd = "email.skipped_lgpd";
    public const string EmailFailed = "email.failed";
    public const string IssueCreated = "issue.created";
    public const string IssueResolved = "issue.resolved";
    public const string AlertRaised = "alert.raised";
    public const string AlertResolved = "alert.resolved";
    public const string FeatureFlagChanged = "featureflag.changed";
    public const string FeatureFlagBlocked = "featureflag.blocked";
    public const string LgpdRequested = "lgpd.requested";
    public const string LgpdAnonymized = "lgpd.anonymized";
}
