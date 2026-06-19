namespace Store.Domain.Operations;

/// <summary>Severidade de uma inconsistência operacional (prioriza a fila do Admin).</summary>
public enum OperationalIssueSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}
