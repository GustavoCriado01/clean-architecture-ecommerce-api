namespace Store.Domain.Privacy;

/// <summary>Ciclo de vida de uma <see cref="DataPrivacyRequest"/> (ADR-045).</summary>
public enum DataPrivacyRequestStatus
{
    /// <summary>Aberta pelo cliente, aguardando revisão do Admin.</summary>
    Pending = 1,

    /// <summary>Admin aprovou; a anonimização será/foi executada.</summary>
    Approved = 2,

    /// <summary>Admin rejeitou (com motivo).</summary>
    Rejected = 3,

    /// <summary>Aprovada e anonimização concluída com sucesso.</summary>
    Completed = 4,

    /// <summary>Cancelada pelo cliente enquanto ainda pendente.</summary>
    Cancelled = 5,

    /// <summary>Falha técnica durante a anonimização (requer nova tentativa).</summary>
    Failed = 6,
}
