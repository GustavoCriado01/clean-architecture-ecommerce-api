namespace Store.Application.Observability;

/// <summary>
/// Nomes canônicos das propriedades de log estruturado (ADR-049). Evita strings soltas
/// e garante que os campos de correlação cruzada saiam SEMPRE com o mesmo nome no JSONL,
/// permitindo busca consistente (ex.: por <c>OrderId</c>/<c>PaymentId</c>/<c>CorrelationId</c>).
/// Use com <c>BeginScope</c>/<c>PushProperty</c> — nunca concatene no texto da mensagem.
/// </summary>
public static class LogFields
{
    public const string EventName = "EventName";
    public const string CorrelationId = "CorrelationId";
    public const string RequestId = "RequestId";
    public const string TraceId = "TraceId";

    public const string UserId = "UserId";
    public const string AdminUserId = "AdminUserId";
    public const string CustomerId = "CustomerId";

    public const string CartId = "CartId";
    public const string OrderId = "OrderId";
    public const string OrderNumber = "OrderNumber";
    public const string PreviousStatus = "PreviousStatus";
    public const string NewStatus = "NewStatus";
    public const string Reason = "Reason";

    public const string PaymentId = "PaymentId";
    public const string ExternalPaymentId = "ExternalPaymentId";
    public const string ProviderEventId = "ProviderEventId";
    public const string ProcessedExternalEventId = "ProcessedExternalEventId";
    public const string Amount = "Amount";

    public const string ShipmentId = "ShipmentId";
    public const string TrackingNumber = "TrackingNumber";
    public const string ShippingSource = "ShippingSource";
    public const string ShippingIntegrationId = "ShippingIntegrationId";

    public const string ProductId = "ProductId";
    public const string Sku = "Sku";
    public const string InventoryReservationId = "InventoryReservationId";
    public const string InventoryMovementId = "InventoryMovementId";
    public const string Quantity = "Quantity";
    public const string PreviousStock = "PreviousStock";
    public const string NewStock = "NewStock";
    public const string DedupKey = "DedupKey";

    public const string OperationalIssueId = "OperationalIssueId";
    public const string OperationalAlertId = "OperationalAlertId";
    public const string Severity = "Severity";
    public const string Type = "Type";
    public const string Source = "Source";

    public const string FinancialReconciliationRunId = "FinancialReconciliationRunId";

    public const string ProviderName = "ProviderName";
    public const string ProviderOperation = "ProviderOperation";
    public const string IdempotencyKey = "IdempotencyKey";

    public const string JobName = "JobName";
    public const string JobRunId = "JobRunId";
    public const string ProcessedCount = "ProcessedCount";
    public const string SuccessCount = "SuccessCount";
    public const string FailedCount = "FailedCount";

    public const string CouponCode = "CouponCode";
    public const string TotalAmount = "TotalAmount";
    public const string EmailType = "EmailType";
    public const string EmailLogId = "EmailLogId";
    public const string EntityType = "EntityType";
    public const string EntityId = "EntityId";
    public const string FlagKey = "FlagKey";
    public const string OldValue = "OldValue";
    public const string NewValue = "NewValue";
    public const string DataPrivacyRequestId = "DataPrivacyRequestId";

    public const string Attempt = "Attempt";
    public const string DurationMs = "DurationMs";
    public const string Status = "Status";
    public const string ErrorCode = "ErrorCode";
    public const string ExceptionType = "ExceptionType";
    public const string SanitizedErrorMessage = "SanitizedErrorMessage";
}
