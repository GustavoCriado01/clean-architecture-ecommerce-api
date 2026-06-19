namespace Store.Application.Operations;

/// <summary>
/// Job diário de consistência (ADR-043): rede de segurança que reexecuta rotinas
/// idempotentes (catch-all) e detecta/escala inconsistências não cobertas pelos jobs
/// rápidos. Auto-corrige só o que é deterministicamente seguro; o resto vira
/// <see cref="Store.Domain.Operations.OrderOperationalIssue"/> + <see cref="Store.Domain.Operations.OperationalAlert"/>.
/// Idempotente; suporta DryRun. NUNCA cobra, baixa estoque, aprova pagamento ou cria
/// frete em duplicidade, e nunca reabre pedido cancelado.
/// </summary>
public interface IConsistencyCheckService
{
    Task<ConsistencyCheckSummary> RunAsync(CancellationToken cancellationToken);
}
