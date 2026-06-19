using Store.Domain.Operations;

namespace Store.Application.Common;

/// <summary>Filtros da busca de alertas operacionais (ADR-041).</summary>
public sealed record OperationalAlertFilters(
    OperationalAlertStatus? Status = null,
    OperationalAlertSeverity? Severity = null,
    OperationalAlertType? Type = null,
    string? Source = null,
    string? EntityType = null,
    string? EntityId = null,
    Guid? OrderId = null,
    string? ProviderName = null,
    string? JobName = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Search = null);
