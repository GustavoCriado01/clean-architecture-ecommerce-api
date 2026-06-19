namespace Store.Domain.Idempotency;

/// <summary>Estado de um <see cref="IdempotencyRecord"/> (ADR-040).</summary>
public enum IdempotencyStatus
{
    /// <summary>Operação reivindicou a chave e está em processamento.</summary>
    InProgress = 1,

    /// <summary>Operação concluída — a resposta pode ser repetida via referência.</summary>
    Completed = 2,

    /// <summary>Operação falhou — a chave pode ser reaproveitada para nova tentativa.</summary>
    Failed = 3,
}
