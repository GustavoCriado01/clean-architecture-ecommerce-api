using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Payments;

namespace Store.Application.Payments.Services;

internal sealed class PaymentRefundService : IPaymentRefundService
{
    private readonly IPaymentGateway _gateway;
    private readonly IPaymentRepository _payments;
    private readonly IResilienceExecutor _resilience;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<PaymentRefundService> _logger;

    public PaymentRefundService(
        IPaymentGateway gateway,
        IPaymentRepository payments,
        IResilienceExecutor resilience,
        IDateTimeProvider clock,
        ILogger<PaymentRefundService> logger)
    {
        _gateway = gateway;
        _payments = payments;
        _resilience = resilience;
        _clock = clock;
        _logger = logger;
    }

    public async Task<bool> TryRefundAsync(Payment payment, Guid orderId, CancellationToken cancellationToken)
    {
        // Inicia o estorno (Approved/LateApproved/RefundFailed → RefundPending).
        // Em re-tentativa já-pendente (ADR-039: timeout manteve RefundPending), não
        // re-transiciona (RefundPending → RefundPending seria inválido).
        if (payment.Status != PaymentStatus.RefundPending)
            payment.BeginRefund(_clock.UtcNow);

        // ADR-039 — idempotência: a mesma key entre tentativas evita estorno duplicado.
        var idempotencyKey = $"payment:{payment.Id}:refund";

        PaymentRefundResult result;
        try
        {
            result = await _resilience.ExecuteAsync(
                ResiliencePipelines.Refund,
                "gateway-refund",
                token => _gateway.RefundAsync(payment.ExternalPaymentId, payment.Amount, orderId, idempotencyKey, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            // ADR-039 — timeout/erro transitório após retries: NÃO marca RefundFailed.
            // Mantém RefundPending para o Worker reconciliar/re-tentar (sem estorno duplo).
            _logger.LogWarning(ex,
                "Estorno do pagamento {PaymentId} (pedido {OrderId}) ficou pendente (provider indisponível).",
                payment.Id, orderId);
            _payments.Update(payment); // permanece RefundPending
            return false;
        }

        if (result.Success)
        {
            payment.ConfirmRefund(_clock.UtcNow);
            _payments.Update(payment);
            _logger.LogInformation("Estorno confirmado para o pagamento {PaymentId} (pedido {OrderId}).", payment.Id, orderId);
            return true;
        }

        // Recusa DEFINITIVA do provider (não transitória) → RefundFailed.
        payment.FailRefund(result.Error ?? "Falha no estorno (provider).", _clock.UtcNow);
        _payments.Update(payment);
        _logger.LogWarning(
            "Estorno NEGADO para o pagamento {PaymentId} (pedido {OrderId}): {Error}",
            payment.Id, orderId, result.Error);
        return false;
    }
}
