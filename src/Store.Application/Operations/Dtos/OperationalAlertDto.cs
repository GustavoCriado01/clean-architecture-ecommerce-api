using Store.Domain.Operations;

namespace Store.Application.Operations.Dtos;

public sealed record OperationalAlertDto(
    Guid Id,
    OperationalAlertType Type,
    OperationalAlertSeverity Severity,
    OperationalAlertStatus Status,
    string Title,
    string Description,
    string Source,
    string? EntityType,
    string? EntityId,
    Guid? OrderId,
    Guid? PaymentId,
    Guid? ShipmentId,
    Guid? OperationalIssueId,
    string? JobName,
    string? ProviderName,
    int OccurrenceCount,
    DateTime FirstOccurredAt,
    DateTime LastOccurredAt,
    DateTime? AcknowledgedAt,
    DateTime? ResolvedAt,
    DateTime? IgnoredAt,
    string? ResolutionNote,
    string? LastError,
    string? CorrelationId,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static OperationalAlertDto From(OperationalAlert a) => new(
        a.Id, a.Type, a.Severity, a.Status, a.Title, a.Description, a.Source,
        a.EntityType, a.EntityId, a.OrderId, a.PaymentId, a.ShipmentId, a.OperationalIssueId,
        a.JobName, a.ProviderName, a.OccurrenceCount, a.FirstOccurredAt, a.LastOccurredAt,
        a.AcknowledgedAt, a.ResolvedAt, a.IgnoredAt, a.ResolutionNote, a.LastError, a.CorrelationId,
        a.CreatedAt, a.UpdatedAt);
}

public sealed record OperationalAlertSummaryDto(
    int OpenTotal,
    int CriticalOpen,
    int WarningOpen,
    int NewLast24h);
