using Store.Domain.Operations;

namespace Store.Application.Operations;

/// <summary>
/// Fonte única das chaves de deduplicação de alertas (ADR-041) — garante que a
/// detecção periódica e os hooks de evento usem a MESMA chave para o mesmo problema.
/// </summary>
public static class OperationalAlertKeys
{
    public static string OrderStuck(Guid orderId, string status) => $"OrderStuck:{orderId:N}:{status}";
    public static string ShipmentCreationFailed(Guid orderId) => $"ShipmentCreationFailed:{orderId:N}";
    public static string ShipmentRetryExhausted(Guid orderId) => $"ShipmentRetryExhausted:{orderId:N}";
    public static string PaidWithoutShipment(Guid orderId) => $"PaidWithoutShipment:{orderId:N}";
    public static string RefundFailed(Guid paymentId) => $"RefundFailed:{paymentId:N}";
    public static string RefundPending(Guid paymentId) => $"RefundPending:{paymentId:N}";
    public static string PaymentReconciliation(Guid paymentId) => $"PaymentReconciliationRequired:{paymentId:N}";
    public static string JobRepeatedFailure(string jobName) => $"JobRepeatedFailure:{jobName}";
    public static string IntegrationFailure(string provider, string operation) => $"IntegrationFailure:{provider}:{operation}";
    public static string IntegrationCircuitOpen(string provider) => $"IntegrationCircuitOpen:{provider}";
    public static string LowStock(Guid productId) => $"LowStock:{productId:N}";
    public static string EmailDeliveryFailure(string templateKey, string? entityId) => $"EmailDeliveryFailure:{templateKey}:{entityId ?? "-"}";
    public static string OperationalIssueOpen(Guid issueId) => $"OperationalIssueOpen:{issueId:N}";

    // Job diário de consistência (ADR-043).
    public static string DuplicateApprovedPayment(Guid orderId) => $"DuplicateApprovedPayment:{orderId:N}";
    public static string MissingConsumeMovement(Guid orderId, Guid productId) => $"MissingConsumeMovement:{orderId:N}:{productId:N}";
    public static string ManualReviewStale(Guid orderId) => $"ManualReviewStale:{orderId:N}";
    public static string ConsistencyAutoFixFailure(string operation) => $"ConsistencyAutoFixFailure:{operation}";
}
