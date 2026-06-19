using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Store.Application.Common;
using Store.Application.Observability;
using Store.Application.Payments.Services;

namespace Store.Api.Controllers;

/// <summary>
/// Webhook de pagamento (ADR-034/036). Recebe eventos do provider e os processa
/// pela MESMA regra do checkout/aprovação manual (IPaymentApprovalService), com
/// idempotência por (provider, eventId). Fica DESLIGADO por padrão
/// (<see cref="ResilienceOptions.PaymentWebhookEnabled"/>) — o gateway atual é fake
/// e a aprovação é manual; ligar quando houver provider real.
///
/// Segurança: em produção, validar a assinatura do provider (HMAC) antes de processar.
/// Aqui aceitamos anônimo porque o provider não usa JWT; a idempotência impede replay
/// de efeitos.
/// </summary>
[ApiController]
[Route("api/payments/webhook")]
[AllowAnonymous]
public sealed class PaymentWebhookController : ControllerBase
{
    private readonly ResilienceOptions _options;
    private readonly ILogger<PaymentWebhookController> _logger;

    public PaymentWebhookController(IOptions<ResilienceOptions> options, ILogger<PaymentWebhookController> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> Receive(
        [FromBody] PaymentWebhookEvent payload,
        [FromServices] IPaymentApprovalService approval,
        CancellationToken cancellationToken)
    {
        if (!_options.PaymentWebhookEnabled)
            return NotFound();

        if (payload is null
            || string.IsNullOrWhiteSpace(payload.Provider)
            || string.IsNullOrWhiteSpace(payload.EventId)
            || payload.PaymentId == Guid.Empty)
        {
            return BadRequest(new { error = "Payload inválido." });
        }

        _logger.LogEvent(LogEvents.WebhookReceived, "Webhook de pagamento recebido.",
            new Dictionary<string, object?>
            {
                [LogFields.ProviderName] = payload.Provider,
                [LogFields.ProviderEventId] = payload.EventId,
                [LogFields.PaymentId] = payload.PaymentId,
                [LogFields.ExternalPaymentId] = payload.ExternalPaymentId,
                [LogFields.Type] = payload.EventType,
            });

        // v1: trata apenas o evento de aprovação. Outros tipos respondem 200 (aceito,
        // sem efeito) para o provider não re-tentar indefinidamente.
        if (IsApprovalEvent(payload.EventType))
        {
            await approval.ApproveAsync(
                new PaymentApprovalRequest(
                    payload.PaymentId,
                    ExternalPaymentId: payload.ExternalPaymentId,
                    Provider: payload.Provider,
                    ProviderEventId: payload.EventId,
                    EventType: payload.EventType),
                cancellationToken);
            _logger.LogEvent(LogEvents.WebhookProcessed, "Webhook de pagamento processado.",
                new Dictionary<string, object?>
                {
                    [LogFields.ProviderName] = payload.Provider,
                    [LogFields.ProviderEventId] = payload.EventId,
                    [LogFields.PaymentId] = payload.PaymentId,
                });
        }
        else
        {
            _logger.LogEvent(LogEvents.WebhookIgnored, "Webhook ignorado (tipo sem efeito na v1).",
                LogFields.Type, payload.EventType);
        }

        // Resposta idempotente: o provider considera entregue.
        return Ok(new { received = true });
    }

    private static bool IsApprovalEvent(string? eventType) =>
        eventType is not null &&
        (eventType.Contains("approved", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("paid", StringComparison.OrdinalIgnoreCase)
            || eventType.Contains("succeeded", StringComparison.OrdinalIgnoreCase));
}

public sealed record PaymentWebhookEvent(
    string Provider,
    string EventId,
    string EventType,
    Guid PaymentId,
    string? ExternalPaymentId = null);
