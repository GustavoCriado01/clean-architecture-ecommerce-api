namespace Store.Domain.Finance;

/// <summary>Severidade de uma divergência de reconciliação (prioriza a fila do Admin).</summary>
public enum FinancialDivergenceSeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3
}
