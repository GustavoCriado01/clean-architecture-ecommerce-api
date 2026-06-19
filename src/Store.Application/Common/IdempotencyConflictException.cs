namespace Store.Application.Common;

/// <summary>
/// Mesma <c>Idempotency-Key</c> reutilizada com payload diferente (ADR-040) → 409.
/// </summary>
public sealed class IdempotencyConflictException : Exception
{
    public IdempotencyConflictException()
        : base("A Idempotency-Key informada já foi usada com um payload diferente.") { }
}

/// <summary>
/// Já existe uma execução em andamento para a mesma operação idempotente (ADR-040)
/// → 409. O cliente deve aguardar o desfecho e reconsultar.
/// </summary>
public sealed class IdempotencyInProgressException : Exception
{
    public IdempotencyInProgressException()
        : base("Uma operação com a mesma chave já está em processamento. Aguarde a conclusão.") { }
}
