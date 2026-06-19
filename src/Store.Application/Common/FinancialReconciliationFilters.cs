using Store.Domain.Finance;

namespace Store.Application.Common;

/// <summary>Filtros de busca de execuções de reconciliação (ADR-042).</summary>
public sealed record FinancialReconciliationRunFilters(
    string? Provider = null,
    FinancialReconciliationStatus? Status = null,
    DateTime? From = null,
    DateTime? To = null);

/// <summary>Filtros de busca de itens/divergências de uma execução (ADR-042).</summary>
public sealed record FinancialReconciliationItemFilters(
    Guid RunId,
    FinancialDivergenceType? DivergenceType = null,
    FinancialDivergenceSeverity? Severity = null,
    FinancialReconciliationItemStatus? Status = null);
