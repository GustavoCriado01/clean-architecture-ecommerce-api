namespace Store.Application.Abstractions.Services;

/// <summary>
/// Guarda de idempotência para eventos externos (webhooks de pagamento/frete) —
/// ADR-036. Garante que o mesmo evento (provider + providerEventId) não seja
/// processado duas vezes, evitando pedido/frete/movimento/e-mail duplicados.
/// </summary>
public interface IIdempotencyGuard
{
    /// <summary>True se o evento já foi processado anteriormente.</summary>
    Task<bool> HasProcessedAsync(string provider, string providerEventId, CancellationToken cancellationToken);

    /// <summary>
    /// Registra o evento como processado (parte da mesma UnitOfWork do efeito). A
    /// unicidade de (provider, providerEventId) é garantida por índice — uma corrida
    /// resulta em violação de unicidade no SaveChanges, tratada pelo chamador.
    /// </summary>
    void MarkProcessed(
        string provider,
        string providerEventId,
        string eventType,
        Guid? orderId = null,
        Guid? paymentId = null,
        string? correlationId = null);
}
