using Store.Domain.Finance;

namespace Store.Application.Finance;

/// <summary>
/// Motor da reconciliação financeira / fechamento (ADR-042): compara a fonte interna
/// (pagamentos do período) com a externa (gateway), classifica divergências, calcula os
/// totais (bruto/líquido/taxa/estorno/diferença) e persiste o <see cref="FinancialReconciliationRun"/>
/// com apenas os itens que exigem atenção. Emite alerta para divergência crítica e abre
/// issue operacional quando a divergência impacta o fluxo do pedido.
/// </summary>
public interface IFinancialReconciliationService
{
    /// <summary>
    /// Executa a reconciliação de um período/provider e retorna o id da execução criada.
    /// Comita ao final (cria o run mesmo em falha controlada do provider).
    /// </summary>
    Task<Guid> RunAsync(
        string? provider,
        DateTime periodStart,
        DateTime periodEnd,
        FinancialReconciliationTrigger trigger,
        Guid? adminUserId,
        CancellationToken cancellationToken);
}
