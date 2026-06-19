using Store.Domain.ValueObjects;

namespace Store.Application.Abstractions.Services;

public interface IPaymentGateway
{
    /// <summary>
    /// Cobra o valor no provider. <paramref name="idempotencyKey"/> (ADR-039) garante
    /// que retries não dupliquem a cobrança. Falhas transitórias/timeout devem ser
    /// lançadas como exceção transitória (a camada de resiliência re-tenta/reconcilia);
    /// recusas definitivas voltam como dado (<c>Approved=false</c>).
    /// </summary>
    Task<PaymentGatewayResult> ChargeAsync(
        Money amount,
        string method,
        Guid orderId,
        string idempotencyKey,
        CancellationToken cancellationToken);

    /// <summary>
    /// Solicita o estorno de uma transação ao provider (ADR-034/039). Usa
    /// <paramref name="idempotencyKey"/> para não duplicar o estorno em retries.
    /// Falhas transitórias/timeout são lançadas como exceção; recusa definitiva volta
    /// como dado (<c>Success=false</c>).
    /// </summary>
    Task<PaymentRefundResult> RefundAsync(
        string? externalPaymentId,
        Money amount,
        Guid orderId,
        string idempotencyKey,
        CancellationToken cancellationToken);

    /// <summary>
    /// Consulta o status atual de uma cobrança no provider, para RECONCILIAÇÃO
    /// (ADR-039) quando o resultado da cobrança ficou incerto (timeout/transitório).
    /// </summary>
    Task<PaymentInquiryResult> GetPaymentStatusAsync(
        Guid orderId,
        string idempotencyKey,
        string? externalPaymentId,
        CancellationToken cancellationToken);
}

public sealed record PaymentGatewayResult(
    bool Approved,
    string? TransactionId,
    string? RefusalReason);

public sealed record PaymentRefundResult(
    bool Success,
    string? RefundTransactionId,
    string? Error);

/// <summary>Status reconciliado de uma cobrança no provider (ADR-039).</summary>
public enum PaymentInquiryStatus
{
    /// <summary>Provider ainda não tem desfecho — manter pendente e tentar depois.</summary>
    Pending,
    Approved,
    Refused,
    /// <summary>Não foi possível determinar (provider indisponível) — tentar depois.</summary>
    Unknown,
}

public sealed record PaymentInquiryResult(
    PaymentInquiryStatus Status,
    string? TransactionId = null,
    string? Detail = null);
