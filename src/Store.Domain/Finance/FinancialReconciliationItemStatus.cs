namespace Store.Domain.Finance;

/// <summary>Ciclo de vida de um item de divergência de reconciliação (ADR-042).</summary>
public enum FinancialReconciliationItemStatus
{
    /// <summary>Divergência aberta, aguardando análise.</summary>
    Open = 1,

    /// <summary>Revisada por um admin (ciente; sem ação corretiva automática).</summary>
    Reviewed = 2,

    /// <summary>Ignorada deliberadamente (ex.: diferença aceitável conhecida).</summary>
    Ignored = 3,

    /// <summary>Resolvida (a causa foi tratada).</summary>
    Resolved = 4
}
