namespace Store.Application.Common;

/// <summary>
/// Configuração da resiliência operacional (seção "Resilience") — ADR-034/035/036.
/// </summary>
public sealed class ResilienceOptions
{
    public const string SectionName = "Resilience";

    /// <summary>
    /// Habilita o estorno automático de pagamentos inconsistentes (aprovação tardia,
    /// pedido não elegível). Quando desligado, esses casos vão direto para revisão manual.
    /// </summary>
    public bool AutoRefundEnabled { get; set; } = true;

    /// <summary>
    /// Prazo (min) para um pedido em AwaitingPayment expirar por falta de pagamento.
    /// Deve ser >= ao prazo da reserva de estoque. Default 30.
    /// </summary>
    public int OrderPaymentExpirationMinutes { get; set; } = 30;

    /// <summary>Máximo de tentativas automáticas de criação de frete antes da revisão manual.</summary>
    public int ShipmentCreationMaxRetries { get; set; } = 5;

    /// <summary>Máximo de tentativas automáticas de cancelamento de frete antes da revisão manual.</summary>
    public int ShipmentCancelMaxRetries { get; set; } = 5;

    /// <summary>Máximo de tentativas automáticas de estorno antes da revisão manual.</summary>
    public int RefundMaxRetries { get; set; } = 5;

    /// <summary>
    /// Horas em status intermediário (Paid/Preparing/AwaitingInvoice/InvoiceIssued)
    /// além das quais o pedido é considerado "preso" e gera issue OrderStuck.
    /// </summary>
    public int StuckOrderThresholdHours { get; set; } = 48;

    /// <summary>
    /// Habilita o endpoint de webhook de pagamento. Default false — o gateway atual é
    /// fake e a aprovação é manual (simulate-approval). Ligar quando houver provider real.
    /// </summary>
    public bool PaymentWebhookEnabled { get; set; }
}
