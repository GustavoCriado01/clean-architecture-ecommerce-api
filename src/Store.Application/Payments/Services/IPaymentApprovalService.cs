namespace Store.Application.Payments.Services;

/// <summary>
/// Ponto ÚNICO de aprovação de pagamento (ADR-034). Usado pelo checkout com cartão,
/// pela aprovação manual (simulate-approval) e pelo webhook do provider. Garante
/// que o caminho feliz (consumir reserva → pedido pago → criar frete) e o caminho
/// de inconsistência (aprovação tardia → não reabrir → estornar/revisar) sigam a
/// MESMA regra, com idempotência para eventos externos.
/// </summary>
public interface IPaymentApprovalService
{
    Task ApproveAsync(PaymentApprovalRequest request, CancellationToken cancellationToken);
}

/// <param name="PaymentId">Pagamento a aprovar.</param>
/// <param name="ExternalPaymentId">Id da transação no provider (reconciliação/estorno).</param>
/// <param name="Provider">Origem do evento (ex.: "stripe"); usado na idempotência.</param>
/// <param name="ProviderEventId">Id único do evento externo; null para aprovação interna/manual.</param>
/// <param name="EventType">Tipo do evento externo (ex.: "payment.approved").</param>
public sealed record PaymentApprovalRequest(
    Guid PaymentId,
    string? ExternalPaymentId = null,
    string? Provider = null,
    string? ProviderEventId = null,
    string? EventType = null);
