namespace Store.Domain.Finance;

/// <summary>Origem do disparo de uma execução de reconciliação (ADR-042).</summary>
public enum FinancialReconciliationTrigger
{
    /// <summary>Disparada manualmente por um admin pela tela do Financeiro.</summary>
    Manual = 1,

    /// <summary>Disparada pelo job recorrente (fechamento do dia anterior).</summary>
    Scheduled = 2
}
