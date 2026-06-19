namespace Store.Application.Orders.Services;

/// <summary>
/// BUGFIX SPRINT — cancelar pedido deve reembolsar automaticamente o pagamento
/// associado quando ele estiver aprovado. Centralizamos a regra aqui para que
/// <c>CancelOrderCommand</c> (cliente + admin) e <c>ChangeOrderStatusCommand</c>
/// (admin) compartilhem a mesma implementação — sem duplicação nem
/// controller-chama-controller.
///
/// Garantias:
///   1. Transição do pedido para Canceled.
///   2. Se existir pagamento e ele estiver Approved → Refund automático
///      na MESMA transação (UnitOfWork).
///   3. Idempotência: pagamento já Refunded/Refused/Canceled/Pending NÃO é
///      reembolsado novamente. Apenas Approved gera refund.
///   4. Logs: "Order {OrderId} cancelled. Payment {PaymentId} automatically refunded."
/// </summary>
public interface IOrderCancellationService
{
    /// <param name="isRefund">
    /// Define o tipo do movimento de devolução de estoque registrado no
    /// livro-razão: <c>true</c> = Refund (fluxo "Reembolsar pagamento"),
    /// <c>false</c> = Cancellation (cancelamento de cliente/admin). A devolução
    /// física em si é automática (reservas consumidas, pedido antes do envio).
    /// </param>
    Task CancelWithAutoRefundAsync(
        Guid orderId,
        string? reason,
        bool isRefund,
        CancellationToken cancellationToken);
}
