using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Operations;

/// <summary>
/// Alerta operacional interno (ADR-041) — item da Central de Alertas do Admin. É a
/// camada de NOTIFICAÇÃO/visibilidade do que precisa de atenção (pedido travado, job
/// falhando, integração com erro, estorno falho, estoque baixo, issue aberta…).
///
/// Distinto de <see cref="OrderOperationalIssue"/> (problema concreto a resolver num
/// pedido): um alerta PODE apontar para uma issue, mas também para job/provider/estoque.
/// Deduplicado por <see cref="DedupKey"/> com <see cref="OccurrenceCount"/> — não vira spam.
/// </summary>
public sealed class OperationalAlert : AggregateRoot
{
    public OperationalAlertType Type { get; private set; }
    public OperationalAlertSeverity Severity { get; private set; }
    public OperationalAlertStatus Status { get; private set; }

    public string Title { get; private set; } = null!;
    public string Description { get; private set; } = null!;

    /// <summary>Origem lógica do alerta (ex.: "DetectionJob", "Integration", "Issue", "Job").</summary>
    public string Source { get; private set; } = null!;

    /// <summary>Chave de deduplicação (ex.: <c>OrderStuck:{orderId}:{status}</c>).</summary>
    public string DedupKey { get; private set; } = null!;

    // Referências opcionais ao recurso relacionado (para deep-link no Admin).
    public string? EntityType { get; private set; }
    public string? EntityId { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? PaymentId { get; private set; }
    public Guid? ShipmentId { get; private set; }
    public Guid? OperationalIssueId { get; private set; }
    public string? JobName { get; private set; }
    public string? ProviderName { get; private set; }

    public int OccurrenceCount { get; private set; }
    public DateTime FirstOccurredAt { get; private set; }
    public DateTime LastOccurredAt { get; private set; }

    public DateTime? AcknowledgedAt { get; private set; }
    public Guid? AcknowledgedByAdminUserId { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public Guid? ResolvedByAdminUserId { get; private set; }
    public DateTime? IgnoredAt { get; private set; }
    public Guid? IgnoredByAdminUserId { get; private set; }

    public string? ResolutionNote { get; private set; }
    public string? LastError { get; private set; }
    public string? MetadataJson { get; private set; }
    public string? CorrelationId { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private OperationalAlert() { }

    public static OperationalAlert Raise(
        OperationalAlertType type,
        OperationalAlertSeverity severity,
        string dedupKey,
        string title,
        string description,
        string source,
        DateTime now,
        string? entityType = null,
        string? entityId = null,
        Guid? orderId = null,
        Guid? paymentId = null,
        Guid? shipmentId = null,
        Guid? operationalIssueId = null,
        string? jobName = null,
        string? providerName = null,
        string? lastError = null,
        string? metadataJson = null,
        string? correlationId = null)
    {
        if (string.IsNullOrWhiteSpace(dedupKey)) throw new DomainException("DedupKey é obrigatória.");
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Título é obrigatório.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Descrição é obrigatória.");
        if (string.IsNullOrWhiteSpace(source)) throw new DomainException("Origem é obrigatória.");

        return new OperationalAlert
        {
            Type = type,
            Severity = severity,
            Status = OperationalAlertStatus.Open,
            DedupKey = dedupKey.Trim(),
            Title = title.Trim(),
            Description = description.Trim(),
            Source = source.Trim(),
            EntityType = Clean(entityType),
            EntityId = Clean(entityId),
            OrderId = orderId,
            PaymentId = paymentId,
            ShipmentId = shipmentId,
            OperationalIssueId = operationalIssueId,
            JobName = Clean(jobName),
            ProviderName = Clean(providerName),
            LastError = Clean(lastError),
            MetadataJson = metadataJson,
            CorrelationId = Clean(correlationId),
            OccurrenceCount = 1,
            FirstOccurredAt = now,
            LastOccurredAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Mais uma ocorrência do MESMO alerta ativo (dedup): incrementa e atualiza.</summary>
    public void RegisterOccurrence(DateTime now, string? lastError = null, OperationalAlertSeverity? escalateTo = null)
    {
        OccurrenceCount++;
        LastOccurredAt = now;
        if (!string.IsNullOrWhiteSpace(lastError)) LastError = lastError.Trim();
        // Severidade só sobe (nunca rebaixa automaticamente).
        if (escalateTo is { } target && target > Severity) Severity = target;
        UpdatedAt = now;
    }

    /// <summary>Reabre um alerta resolvido/ignorado (mesma chave, dentro do cooldown).</summary>
    public void Reopen(DateTime now, string? lastError = null)
    {
        Status = OperationalAlertStatus.Open;
        OccurrenceCount++;
        LastOccurredAt = now;
        if (!string.IsNullOrWhiteSpace(lastError)) LastError = lastError.Trim();
        AcknowledgedAt = null;
        AcknowledgedByAdminUserId = null;
        ResolvedAt = null;
        ResolvedByAdminUserId = null;
        IgnoredAt = null;
        IgnoredByAdminUserId = null;
        ResolutionNote = null;
        UpdatedAt = now;
    }

    public void Acknowledge(Guid adminUserId, DateTime now)
    {
        if (IsTerminal()) throw new DomainException($"Alerta em estado terminal ({Status}) não pode ser reconhecido.");
        Status = OperationalAlertStatus.Acknowledged;
        AcknowledgedAt = now;
        AcknowledgedByAdminUserId = adminUserId;
        UpdatedAt = now;
    }

    public void Resolve(Guid adminUserId, string? note, DateTime now)
    {
        if (Status == OperationalAlertStatus.Resolved)
            throw new DomainException("Alerta já está resolvido.");
        Status = OperationalAlertStatus.Resolved;
        ResolvedAt = now;
        ResolvedByAdminUserId = adminUserId;
        ResolutionNote = Clean(note);
        UpdatedAt = now;
    }

    public void Ignore(Guid adminUserId, string? note, DateTime now)
    {
        if (Status == OperationalAlertStatus.Ignored)
            throw new DomainException("Alerta já está ignorado.");
        Status = OperationalAlertStatus.Ignored;
        IgnoredAt = now;
        IgnoredByAdminUserId = adminUserId;
        ResolutionNote = Clean(note) ?? ResolutionNote;
        UpdatedAt = now;
    }

    /// <summary>Resolução automática (sistema) — ex.: issue vinculada foi resolvida.</summary>
    public void AutoResolve(DateTime now, string? note = null)
    {
        if (Status == OperationalAlertStatus.Resolved) return;
        Status = OperationalAlertStatus.Resolved;
        ResolvedAt = now;
        ResolutionNote = Clean(note);
        UpdatedAt = now;
    }

    public bool IsActive() => Status is OperationalAlertStatus.Open or OperationalAlertStatus.Acknowledged;
    public bool IsTerminal() => Status is OperationalAlertStatus.Resolved or OperationalAlertStatus.Ignored;

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
