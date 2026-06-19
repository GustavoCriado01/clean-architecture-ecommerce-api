using Store.Domain.Operations;

namespace Store.Application.Common;

public sealed record OperationalIssueFilters(
    OperationalIssueStatus? Status = null,
    OperationalIssueType? Type = null,
    OperationalIssueSeverity? Severity = null,
    Guid? OrderId = null);
