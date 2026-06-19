using Store.Domain.Payments;

namespace Store.Application.Payments.Services;

/// <summary>
/// Encapsula a tentativa de estorno junto ao gateway com as transições resilientes
/// do pagamento (ADR-034): BeginRefund → gateway → ConfirmRefund / FailRefund. NÃO
/// salva (o caller controla a UnitOfWork). Fonte única usada pelo cancelamento/
/// reembolso e pela compensação de pagamento tardio.
/// </summary>
public interface IPaymentRefundService
{
    /// <summary>
    /// Tenta estornar o pagamento. Retorna true se o gateway confirmou (pagamento →
    /// Refunded); false se falhou (pagamento → RefundFailed, com o motivo registrado).
    /// </summary>
    Task<bool> TryRefundAsync(Payment payment, Guid orderId, CancellationToken cancellationToken);
}
