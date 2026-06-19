namespace Store.Application.Abstractions.Services;

/// <summary>
/// Fonte EXTERNA de dados para a reconciliação financeira (ADR-042): o extrato/liquidação
/// do gateway. Abstrai o provider (hoje fake; amanhã Mercado Pago u outro) — multi-provider
/// pronto via <see cref="Provider"/>. Nunca expõe credenciais/segredos.
///
/// NÃO confundir com <see cref="IPaymentGateway.GetPaymentStatusAsync"/> (reconciliação de
/// UMA cobrança incerta, ADR-039): aqui o foco é o fechamento de um PERÍODO.
/// </summary>
public interface IPaymentReconciliationProvider
{
    /// <summary>Nome lógico do provider (ex.: "Fake", "MercadoPago"). Casa com a config.</summary>
    string Provider { get; }

    /// <summary>Registros de pagamento do provider no período (extrato).</summary>
    Task<IReadOnlyList<ExternalPaymentReconciliationRecord>> GetPaymentsAsync(
        DateTime periodStart,
        DateTime periodEnd,
        CancellationToken cancellationToken);

    /// <summary>Consulta um registro específico do provider (uso pontual/evolução).</summary>
    Task<ExternalPaymentReconciliationRecord?> GetPaymentByExternalIdAsync(
        string externalPaymentId,
        CancellationToken cancellationToken);
}

/// <summary>Status de um pagamento conforme o provider externo (ADR-042).</summary>
public enum ExternalPaymentStatus
{
    Approved = 1,
    Refused = 2,
    Refunded = 3,
    Pending = 4,
    Canceled = 5,
    Chargeback = 6,
    Unknown = 7
}

/// <summary>
/// Registro de um pagamento na fonte externa (gateway) para reconciliação (ADR-042).
/// Valores em decimal (dado bruto do provider) + moeda; o motor converte para Money.
/// </summary>
public sealed record ExternalPaymentReconciliationRecord(
    string Provider,
    string ExternalPaymentId,
    string? ExternalOrderReference,
    decimal GrossAmount,
    decimal NetAmount,
    decimal FeeAmount,
    decimal RefundedAmount,
    decimal ChargebackAmount,
    ExternalPaymentStatus Status,
    string? PaymentMethod,
    DateTime? ApprovedAt,
    DateTime? SettledAt,
    string Currency = "BRL",
    string? MetadataJson = null);
