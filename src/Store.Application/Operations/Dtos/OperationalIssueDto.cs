using Store.Domain.Operations;

namespace Store.Application.Operations.Dtos;

public sealed record OperationalIssueDto(
    Guid Id,
    Guid OrderId,
    Guid? PaymentId,
    Guid? ShipmentId,
    OperationalIssueType IssueType,
    OperationalIssueStatus Status,
    OperationalIssueSeverity Severity,
    string Description,
    string? Resolution,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ResolvedAt,
    Guid? ResolvedByAdminUserId,
    string? CorrelationId,
    string? MetadataJson,
    string? LastError,
    int RetryCount);
