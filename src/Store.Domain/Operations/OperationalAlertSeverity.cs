namespace Store.Domain.Operations;

/// <summary>Severidade de um <see cref="OperationalAlert"/> (ADR-041).</summary>
public enum OperationalAlertSeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3,
}
