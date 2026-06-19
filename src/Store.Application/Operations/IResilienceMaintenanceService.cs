namespace Store.Application.Operations;

/// <summary>
/// Rotinas de manutenção da resiliência operacional disparadas pelo Worker
/// (ADR-034/035). Cada método é idempotente, respeita limites de tentativa e nunca
/// altera estados terminais indevidamente.
/// </summary>
public interface IResilienceMaintenanceService
{
    /// <summary>Expira pedidos em AwaitingPayment fora do prazo (libera reservas).</summary>
    Task<int> ExpireAwaitingPaymentOrdersAsync(int batchSize, CancellationToken cancellationToken);

    /// <summary>Reprocessa fretes em PendingCreation/CreationFailed.</summary>
    Task<int> RetryShipmentCreationsAsync(int batchSize, CancellationToken cancellationToken);

    /// <summary>Re-tenta estornos pendentes/falhos associados a issues abertas.</summary>
    Task<int> RetryFailedRefundsAsync(int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Reconcilia cobranças incertas (ADR-039): consulta o provider e aprova/recusa
    /// o pagamento pendente conforme o desfecho, sem recobrar.
    /// </summary>
    Task<int> ReconcilePendingPaymentsAsync(int batchSize, CancellationToken cancellationToken);

    /// <summary>Detecta pedidos presos em status intermediário e abre issue OrderStuck.</summary>
    Task<int> DetectStuckOrdersAsync(int batchSize, CancellationToken cancellationToken);
}
