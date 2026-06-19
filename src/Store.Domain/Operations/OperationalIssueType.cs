namespace Store.Domain.Operations;

/// <summary>
/// Categoria de uma inconsistência operacional do fluxo de pedido/pagamento/frete
/// (ADR-034). NÃO confundir com <see cref="Store.Domain.Auditing.AdminAuditAction"/>
/// (ação administrativa) nem com <see cref="Store.Domain.Inventory.MovementType"/>
/// (movimento de estoque): aqui o foco é um PROBLEMA do fluxo que pode exigir
/// compensação automática ou revisão manual.
/// </summary>
public enum OperationalIssueType
{
    /// <summary>Pagamento aprovado depois de o pedido já estar cancelado.</summary>
    PaymentApprovedAfterCancellation = 1,

    /// <summary>Pagamento aprovado depois de a reserva de estoque ter expirado.</summary>
    PaymentApprovedAfterReservationExpired = 2,

    /// <summary>Pagamento aprovado depois de o pedido ter expirado por timeout.</summary>
    PaymentApprovedAfterOrderExpired = 3,

    /// <summary>Webhook/evento de pagamento recebido em duplicidade.</summary>
    PaymentWebhookDuplicated = 4,

    /// <summary>Webhook/evento de pagamento fora de ordem (ex.: failed após approved).</summary>
    PaymentWebhookOutOfOrder = 5,

    /// <summary>Criação de frete falhou depois de o pagamento ter sido aprovado.</summary>
    ShipmentCreationFailedAfterPayment = 6,

    /// <summary>Pagamento tardio aprovado mas não há mais estoque disponível.</summary>
    StockUnavailableAfterLatePayment = 7,

    /// <summary>O estorno do pagamento falhou no provider.</summary>
    RefundFailed = 8,

    /// <summary>O cancelamento de um frete já criado falhou no provider.</summary>
    ShipmentCancelFailed = 9,

    /// <summary>Uma transição de status inválida foi recebida (não aplicada).</summary>
    InvalidStatusTransition = 10,

    /// <summary>Pedido preso em status intermediário além do SLA esperado.</summary>
    OrderStuck = 11,

    /// <summary>Provider externo (pagamento/frete) indisponível.</summary>
    ProviderUnavailable = 12,

    /// <summary>Evento externo desconhecido/não mapeado.</summary>
    UnknownExternalEvent = 13,

    /// <summary>
    /// Cobrança ficou incerta (timeout/erro transitório) e precisa de reconciliação
    /// com o provider antes de aprovar/recusar (ADR-039).
    /// </summary>
    PaymentReconciliationRequired = 14,

    /// <summary>
    /// Divergência da reconciliação financeira (ADR-042) que IMPACTA o fluxo operacional
    /// do pedido/pagamento e exige tratamento (ex.: pagamento do provider sem registro
    /// interno, faltante no provider, chargeback, duplicidade). Nem toda divergência
    /// financeira vira issue — só as que demandam ação operacional.
    /// </summary>
    FinancialReconciliationDivergence = 15,

    /// <summary>
    /// A criação automática de envio está DESLIGADA por feature flag (ADR-046). NÃO é erro
    /// técnico: o pedido foi pago, mas o envio aguarda ação manual enquanto o kill switch
    /// estiver ativo. Severidade baixa/informativa.
    /// </summary>
    AutomaticShipmentDisabled = 16
}
