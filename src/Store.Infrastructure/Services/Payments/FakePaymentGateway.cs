using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.ValueObjects;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Payments;

internal sealed class FakePaymentGateway : IPaymentGateway
{
    private readonly IOptionsMonitor<PaymentGatewayOptions> _options;

    public FakePaymentGateway(IOptionsMonitor<PaymentGatewayOptions> options)
    {
        _options = options;
    }

    public Task<PaymentGatewayResult> ChargeAsync(
        Money amount,
        string method,
        Guid orderId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        // ADR-039: falha transitória/timeout é exceção (pipeline re-tenta/reconcilia);
        // recusa definitiva volta como dado.
        if (_options.CurrentValue.Mode == FakePaymentMode.Transient)
            throw new TransientIntegrationException("Provider de pagamento indisponível (fake transient).");

        var transactionId = $"FAKE-{Guid.NewGuid():N}";
        var approved = ResolveApproval(_options.CurrentValue.Mode);

        return Task.FromResult(approved
            ? new PaymentGatewayResult(true, transactionId, null)
            : new PaymentGatewayResult(false, transactionId, "Cartão recusado pela emissora (fake)."));
    }

    public Task<PaymentRefundResult> RefundAsync(
        string? externalPaymentId,
        Money amount,
        Guid orderId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        // ADR-039: transitório → exceção (pipeline re-tenta; caller mantém RefundPending).
        if (_options.CurrentValue.RefundMode == FakeRefundMode.Transient)
            throw new TransientIntegrationException("Provider de estorno indisponível (fake transient).");

        // Modo de estorno em config separada: permite testar RefundFailed sem
        // afetar o fluxo de cobrança (ADR-034).
        var success = _options.CurrentValue.RefundMode switch
        {
            FakeRefundMode.AlwaysFail => false,
            FakeRefundMode.Random => Random.Shared.Next(0, 2) == 1,
            _ => true,
        };

        var refundTxId = $"FAKE-RFND-{Guid.NewGuid():N}";
        return Task.FromResult(success
            ? new PaymentRefundResult(true, refundTxId, null)
            : new PaymentRefundResult(false, null, "Estorno recusado pela adquirente (fake)."));
    }

    public Task<PaymentInquiryResult> GetPaymentStatusAsync(
        Guid orderId,
        string idempotencyKey,
        string? externalPaymentId,
        CancellationToken cancellationToken)
    {
        // Reconciliação simulada (ADR-039): o desfecho vem de ReconcileStatus, não
        // de Mode (Mode pode estar em Transient para forçar a reconciliação).
        var status = _options.CurrentValue.ReconcileStatus switch
        {
            FakeReconcileStatus.Approved => PaymentInquiryStatus.Approved,
            FakeReconcileStatus.Refused => PaymentInquiryStatus.Refused,
            _ => PaymentInquiryStatus.Pending,
        };

        var txId = status == PaymentInquiryStatus.Approved ? $"FAKE-{Guid.NewGuid():N}" : null;
        return Task.FromResult(new PaymentInquiryResult(status, txId));
    }

    private static bool ResolveApproval(FakePaymentMode mode) => mode switch
    {
        FakePaymentMode.AlwaysApprove => true,
        FakePaymentMode.AlwaysRefuse => false,
        FakePaymentMode.Random => Random.Shared.Next(0, 2) == 1,
        _ => true,
    };
}
