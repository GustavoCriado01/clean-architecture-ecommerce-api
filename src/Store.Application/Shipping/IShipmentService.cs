namespace Store.Application.Shipping;

/// <summary>
/// Orquestra o ciclo de vida do frete (ADR-035): criação após o pagamento, retry
/// de criação com falha (Worker/Admin) e solicitação de cancelamento. A criação é
/// resiliente — uma falha NÃO cancela o pedido; gera issue e deixa o frete em
/// CreationFailed para reprocessamento.
/// </summary>
public interface IShipmentService
{
    /// <summary>
    /// Cria o frete de um pedido recém-pago (idempotente: no-op se já existir).
    /// Salva a própria operação. Em caso de falha do provider, registra issue e
    /// deixa o frete em CreationFailed — sem propagar exceção para o pagamento.
    /// </summary>
    Task CreateForPaidOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Re-tenta a criação de um frete em PendingCreation/CreationFailed (Worker/Admin).
    /// Salva a própria operação. Esgotadas as tentativas, marca o frete e o pedido
    /// para revisão manual.
    /// </summary>
    Task RetryCreationAsync(Guid shipmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Solicita o cancelamento do frete de um pedido que está sendo cancelado.
    /// NÃO salva (participa da transação do cancelamento). No-op se não houver frete
    /// cancelável. Em caso de falha, registra issue ShipmentCancelFailed.
    /// </summary>
    Task RequestCancelForOrderAsync(Guid orderId, CancellationToken cancellationToken);
}
