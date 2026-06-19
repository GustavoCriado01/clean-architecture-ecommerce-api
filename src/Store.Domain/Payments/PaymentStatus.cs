namespace Store.Domain.Payments;

public enum PaymentStatus
{
    Pending = 1,
    Approved = 2,
    Refused = 3,
    Canceled = 4,
    Refunded = 5,

    // Resiliência operacional (ADR-034). Novos valores no fim do enum preservam
    // os históricos 1-5 já persistidos.
    //
    // RefundPending        — estorno solicitado ao gateway, ainda não confirmado
    //                        (ou em retry). Estado intermediário do reembolso.
    // RefundFailed         — o gateway recusou/errou o estorno; abre issue e vai
    //                        para retry/revisão manual. Pode voltar a RefundPending.
    // LateApproved         — pagamento aprovado tardiamente, quando o pedido já não
    //                        está elegível (cancelado/expirado/reserva liberada). NÃO
    //                        reabre o pedido; gera issue e tentativa de estorno.
    // RequiresManualReview — pagamento que o fluxo automático não resolve sozinho.
    RefundPending = 6,
    RefundFailed = 7,
    LateApproved = 8,
    RequiresManualReview = 9
}
