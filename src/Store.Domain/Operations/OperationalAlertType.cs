namespace Store.Domain.Operations;

/// <summary>
/// Categoria de um <see cref="OperationalAlert"/> (ADR-041) — central de alertas do
/// Admin. NÃO confundir com <see cref="OperationalIssueType"/> (problema a resolver
/// num pedido): o alerta é a camada de NOTIFICAÇÃO/visibilidade e pode apontar para
/// issue, pedido, job, provider ou estoque.
/// </summary>
public enum OperationalAlertType
{
    OrderStuck = 1,
    PaymentFailed = 2,
    PaymentReconciliationRequired = 3,
    RefundFailed = 4,
    ShipmentCreationFailed = 5,
    ShipmentRetryExhausted = 6,
    IntegrationFailure = 7,
    IntegrationCircuitOpen = 8,
    ExternalProviderTimeout = 9,
    JobRepeatedFailure = 10,
    WebhookProcessingFailure = 11,
    WebhookOutOfOrder = 12,
    LowStock = 13,
    OutOfStock = 14,
    EmailDeliveryFailure = 15,
    StorageUploadFailure = 16,
    AbandonedCartJobFailure = 17,
    OperationalIssueOpen = 18,
    ShippingFallbackOveruse = 19,

    /// <summary>Reservado para evolução futura (atividade suspeita de segurança).</summary>
    SecuritySuspiciousActivity = 20,

    /// <summary>
    /// Divergência financeira relevante encontrada na reconciliação/fechamento (ADR-042):
    /// faltante no provider/interno, valor divergente, chargeback, duplicidade etc.
    /// </summary>
    FinancialReconciliationDivergence = 21,

    /// <summary>
    /// O job diário de consistência (ADR-043) tentou aplicar uma correção segura, mas a
    /// operação falhou — exige atenção (a rotina rápida pode reprocessar, mas registramos).
    /// </summary>
    ConsistencyAutoFixFailure = 22,

    /// <summary>
    /// Uma feature flag crítica foi desligada intencionalmente pelo Admin (ADR-046) —
    /// alerta informativo/aviso de que um comportamento operacional está pausado.
    /// Resolvido automaticamente quando a flag é religada.
    /// </summary>
    FeatureFlagDisabled = 23,
}
