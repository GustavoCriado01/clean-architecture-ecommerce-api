namespace Store.Domain.Operations;

/// <summary>Ciclo de vida de uma <see cref="OrderOperationalIssue"/>.</summary>
public enum OperationalIssueStatus
{
    /// <summary>Aberta, aguardando tratamento (automático ou manual).</summary>
    Open = 1,

    /// <summary>Em tratamento (retry automático em andamento ou admin assumiu).</summary>
    InProgress = 2,

    /// <summary>Resolvida (compensação automática bem-sucedida ou ação manual do admin).</summary>
    Resolved = 3,

    /// <summary>Ignorada deliberadamente por um admin (não exige ação).</summary>
    Ignored = 4,

    /// <summary>Falhou de forma definitiva após esgotar tentativas; exige revisão manual.</summary>
    Failed = 5
}
