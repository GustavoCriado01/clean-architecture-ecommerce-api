using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Idempotency;

/// <summary>
/// Registro de idempotência a nível de REQUISIÇÃO (ADR-040). Garante que uma
/// operação crítica (checkout, criar pagamento, reembolso…) identificada por
/// <c>(Scope, Key)</c> seja processada uma única vez: a unicidade de (Scope, Key)
/// no banco serializa corridas; o resultado é guardado para repetir a resposta.
///
/// Distinto de <see cref="Operations.ProcessedExternalEvent"/> (idempotência de
/// EVENTOS externos/webhook, retenção própria) — ADR-036.
/// </summary>
public sealed class IdempotencyRecord : Entity
{
    public string Scope { get; private set; } = null!;
    public string Key { get; private set; } = null!;

    /// <summary>Hash do payload — mesma key com payload diferente é conflito.</summary>
    public string? RequestHash { get; private set; }

    public IdempotencyStatus Status { get; private set; }

    /// <summary>Tipo do recurso criado (ex.: "Order", "Payment").</summary>
    public string? ResponseReferenceType { get; private set; }

    /// <summary>Id do recurso criado — usado para repetir a resposta de forma idempotente.</summary>
    public Guid? ResponseReferenceId { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public string? MetadataJson { get; private set; }

    private IdempotencyRecord() { }

    public IdempotencyRecord(
        string scope,
        string key,
        string? requestHash,
        DateTime now,
        TimeSpan ttl,
        string? metadataJson = null)
    {
        if (string.IsNullOrWhiteSpace(scope)) throw new DomainException("Scope da idempotência é obrigatório.");
        if (string.IsNullOrWhiteSpace(key)) throw new DomainException("Key da idempotência é obrigatória.");

        Scope = scope.Trim();
        Key = key.Trim();
        RequestHash = string.IsNullOrWhiteSpace(requestHash) ? null : requestHash.Trim();
        Status = IdempotencyStatus.InProgress;
        CreatedAt = now;
        ExpiresAt = now.Add(ttl);
        MetadataJson = metadataJson;
    }

    public bool IsExpired(DateTime now) => now >= ExpiresAt;

    public void MarkCompleted(string referenceType, Guid referenceId, DateTime now)
    {
        Status = IdempotencyStatus.Completed;
        ResponseReferenceType = string.IsNullOrWhiteSpace(referenceType) ? null : referenceType.Trim();
        ResponseReferenceId = referenceId;
        CompletedAt = now;
    }

    public void MarkFailed(DateTime now)
    {
        Status = IdempotencyStatus.Failed;
        CompletedAt = now;
    }
}
