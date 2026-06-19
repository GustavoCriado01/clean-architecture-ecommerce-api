using Store.Domain.ValueObjects;

namespace Store.Domain.Finance;

/// <summary>
/// Totais financeiros agregados de uma execução de reconciliação (ADR-042). Todos em
/// <see cref="Money"/> (mesma moeda). A taxa é separada da divergência:
/// <c>NetDifference = InternalGross - ProviderNet - Refunded</c> mede o que esperávamos
/// receber líquido contra o que o provider informou; <c>GrossDifference</c> compara só
/// os brutos. Diferença explicada por taxa NÃO é divergência real.
/// </summary>
public sealed record FinancialReconciliationTotals(
    Money TotalInternalGrossAmount,
    Money TotalProviderGrossAmount,
    Money TotalProviderNetAmount,
    Money TotalProviderFeesAmount,
    Money TotalRefundedAmount,
    Money TotalChargebackAmount,
    Money GrossDifferenceAmount,
    Money NetDifferenceAmount);

/// <summary>Contadores de uma execução de reconciliação (ADR-042).</summary>
public sealed record FinancialReconciliationCounters(
    int TotalOrders,
    int TotalPayments,
    int TotalMatched,
    int TotalDivergent,
    int TotalMissingInProvider,
    int TotalMissingInternally);
