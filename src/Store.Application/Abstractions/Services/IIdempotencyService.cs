namespace Store.Application.Abstractions.Services;

/// <summary>
/// Idempotência a nível de REQUISIÇÃO (ADR-040). Reivindica uma chave
/// <c>(scope, key)</c> de forma atômica (unicidade no banco arbitra corridas) e
/// guarda a referência do recurso criado para repetir a resposta. Evolui o
/// mecanismo de <c>IIdempotencyGuard</c> (que cobre eventos externos/webhook).
/// </summary>
public interface IIdempotencyService
{
    /// <summary>
    /// Tenta reivindicar <c>(scope, key)</c>. Pode lançar
    /// <see cref="IdempotencyConflictException"/> quando a mesma key reaparece com
    /// payload diferente.
    /// </summary>
    Task<IdempotencyBeginResult> BeginAsync(
        string scope,
        string key,
        string? requestHash,
        CancellationToken cancellationToken);

    /// <summary>Marca a operação concluída, guardando a referência do recurso criado.</summary>
    Task CompleteAsync(
        string scope,
        string key,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken);

    /// <summary>Marca a operação como falha — libera a key para nova tentativa.</summary>
    Task FailAsync(string scope, string key, CancellationToken cancellationToken);
}

/// <summary>Desfecho de <see cref="IIdempotencyService.BeginAsync"/>.</summary>
public enum IdempotencyOutcome
{
    /// <summary>Chave reivindicada agora — siga com o processamento.</summary>
    Started,

    /// <summary>Já concluída antes — repita a resposta usando <see cref="IdempotencyBeginResult.ReferenceId"/>.</summary>
    AlreadyCompleted,

    /// <summary>Há uma execução concorrente em andamento para a mesma chave.</summary>
    InProgress,
}

public sealed record IdempotencyBeginResult(
    IdempotencyOutcome Outcome,
    string? ReferenceType = null,
    Guid? ReferenceId = null);

/// <summary>Scopes de idempotência por fluxo crítico (ADR-040).</summary>
public static class IdempotencyScopes
{
    public const string Checkout = "Checkout";
    public const string PaymentCreate = "PaymentCreate";
    public const string Refund = "Refund";
    public const string ShipmentCreate = "ShipmentCreate";

    /// <summary>Ajuste manual de estoque (ADR-044): evita duplo efeito por duplo clique/retry.</summary>
    public const string StockAdjust = "StockAdjust";
}
