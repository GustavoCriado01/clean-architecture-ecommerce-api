namespace Store.Application.Abstractions.Services;

/// <summary>
/// Motor de recuperação de carrinho abandonado (orquestração na Application,
/// para ser testável; o Worker apenas dispara). Identifica carrinhos elegíveis,
/// cria o registro de recuperação, gera token seguro e enfileira o e-mail.
/// </summary>
public interface IAbandonedCartRecoveryService
{
    /// <summary>
    /// Processa uma passada: busca carrinhos abandonados elegíveis, cria as
    /// recuperações e enfileira os e-mails. Idempotente entre execuções e
    /// resiliente a falhas individuais. Retorna o resumo da passada.
    /// </summary>
    Task<AbandonedCartRunSummary> ProcessAbandonedCartsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Marca como recuperada (convertida) a recuperação ativa de um carrinho,
    /// quando um pedido é criado a partir dele. No-op quando não há recuperação
    /// ativa. <b>Não</b> persiste — participa da transação do chamador (checkout).
    /// </summary>
    Task MarkRecoveredForCartAsync(Guid cartId, Guid orderId, CancellationToken cancellationToken);
}

/// <summary>Resumo de uma execução do motor de recuperação (telemetria/teste).</summary>
public sealed record AbandonedCartRunSummary(int Eligible, int Sent, int Failed)
{
    public static AbandonedCartRunSummary Empty { get; } = new(0, 0, 0);
}
