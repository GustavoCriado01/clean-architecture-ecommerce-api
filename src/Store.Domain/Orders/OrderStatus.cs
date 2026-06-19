namespace Store.Domain.Orders;

public enum OrderStatus
{
    Created = 1,
    AwaitingPayment = 2,
    Paid = 3,
    Preparing = 4,
    Shipped = 5,
    Delivered = 6,
    Canceled = 7,
    Refunded = 8,
    // Notas fiscais (módulo NF-e). Ficam entre Preparing e Shipped no fluxo:
    // Preparing → AwaitingInvoice → InvoiceIssued → Shipped. Códigos novos (9,10)
    // preservam os valores históricos 1-8 já persistidos.
    AwaitingInvoice = 9,
    InvoiceIssued = 10,

    // Resiliência operacional (ADR-034). Novos valores no fim do enum preservam
    // os históricos 1-10 já persistidos.
    //
    // Expired              — pedido AwaitingPayment estourou o prazo sem pagamento;
    //                        as reservas são liberadas. Terminal comercial.
    // Failed               — falha técnica durante o checkout (pedido criado mas
    //                        o pagamento não pôde ser iniciado). Terminal comercial.
    // RequiresManualReview — o fluxo automático não consegue decidir com segurança
    //                        (frete falhou após pagamento, estorno falhou, pagamento
    //                        tardio sem estoque). Sai daqui apenas por ação manual.
    Expired = 11,
    Failed = 12,
    RequiresManualReview = 13
}
