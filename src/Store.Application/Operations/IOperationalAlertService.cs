using Store.Domain.Operations;

namespace Store.Application.Operations;

/// <summary>
/// Ponto único de emissão de alertas operacionais (ADR-041). Faz deduplicação por
/// <see cref="OperationalAlertRequest.DedupKey"/>: se já há alerta ATIVO com a chave,
/// incrementa a ocorrência; se houve um resolvido/ignorado dentro do cooldown,
/// reabre; senão, cria um novo. Apenas ENCENA (Add/Update) — o caller comita
/// (mesma convenção do <see cref="IOperationalIssueService"/>).
/// </summary>
public interface IOperationalAlertService
{
    Task<OperationalAlert> RaiseAsync(OperationalAlertRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Resolve automaticamente o alerta ativo da chave (ex.: a issue vinculada foi
    /// resolvida). No-op se não houver alerta ativo. Apenas encena.
    /// </summary>
    Task ResolveByDedupKeyAsync(string dedupKey, string? note, CancellationToken cancellationToken);
}

/// <summary>Parâmetros para emitir/atualizar um alerta operacional (ADR-041).</summary>
public sealed record OperationalAlertRequest(
    OperationalAlertType Type,
    OperationalAlertSeverity Severity,
    string DedupKey,
    string Title,
    string Description,
    string Source,
    string? EntityType = null,
    string? EntityId = null,
    Guid? OrderId = null,
    Guid? PaymentId = null,
    Guid? ShipmentId = null,
    Guid? OperationalIssueId = null,
    string? JobName = null,
    string? ProviderName = null,
    string? LastError = null,
    string? MetadataJson = null,
    string? CorrelationId = null,
    /// <summary>Quando reincide num alerta ativo, eleva a severidade até este valor (nunca rebaixa).</summary>
    OperationalAlertSeverity? EscalateTo = null);
