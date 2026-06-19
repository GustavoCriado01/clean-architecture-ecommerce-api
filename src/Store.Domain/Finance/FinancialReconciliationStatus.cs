namespace Store.Domain.Finance;

/// <summary>
/// Ciclo de vida de uma execução de reconciliação financeira (ADR-042). Distinto da
/// "reconciliação de cobrança incerta" (ADR-039), que opera por pagamento individual.
/// </summary>
public enum FinancialReconciliationStatus
{
    /// <summary>Criada, ainda não iniciada.</summary>
    Pending = 1,

    /// <summary>Em execução (comparando fontes interna e externa).</summary>
    Running = 2,

    /// <summary>Concluída sem divergências.</summary>
    Completed = 3,

    /// <summary>Concluída, porém com divergências que exigem atenção.</summary>
    CompletedWithDivergences = 4,

    /// <summary>Falhou de forma controlada (ex.: provider indisponível).</summary>
    Failed = 5
}
