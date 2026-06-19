namespace Store.Domain.Operations;

/// <summary>Ciclo de vida de um <see cref="OperationalAlert"/> (ADR-041).</summary>
public enum OperationalAlertStatus
{
    /// <summary>Novo/ativo — exige atenção.</summary>
    Open = 1,

    /// <summary>Alguém viu e assumiu o acompanhamento.</summary>
    Acknowledged = 2,

    /// <summary>Problema resolvido.</summary>
    Resolved = 3,

    /// <summary>A operação decidiu ignorar.</summary>
    Ignored = 4,
}
