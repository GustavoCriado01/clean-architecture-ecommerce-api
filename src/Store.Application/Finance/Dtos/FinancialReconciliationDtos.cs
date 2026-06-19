using Store.Application.Common.Dtos;
using Store.Domain.Finance;
using Store.Domain.Payments;

namespace Store.Application.Finance.Dtos;

/// <summary>Resumo de uma execução de reconciliação (ADR-042) — para lista e cabeçalho.</summary>
public sealed record FinancialReconciliationRunDto(
    Guid Id,
    string Provider,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    string Currency,
    FinancialReconciliationStatus Status,
    FinancialReconciliationTrigger TriggeredBy,
    Guid? StartedByAdminUserId,
    DateTime StartedAt,
    DateTime? FinishedAt,
    MoneyDto TotalInternalGrossAmount,
    MoneyDto TotalProviderGrossAmount,
    MoneyDto TotalProviderNetAmount,
    MoneyDto TotalProviderFeesAmount,
    MoneyDto TotalRefundedAmount,
    MoneyDto TotalChargebackAmount,
    MoneyDto GrossDifferenceAmount,
    MoneyDto NetDifferenceAmount,
    int TotalOrders,
    int TotalPayments,
    int TotalMatched,
    int TotalDivergent,
    int TotalMissingInProvider,
    int TotalMissingInternally,
    string? FailureReason,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static FinancialReconciliationRunDto From(FinancialReconciliationRun r) => new(
        r.Id, r.Provider, r.PeriodStart, r.PeriodEnd, r.Currency, r.Status, r.TriggeredBy,
        r.StartedByAdminUserId, r.StartedAt, r.FinishedAt,
        M(r.TotalInternalGrossAmount), M(r.TotalProviderGrossAmount), M(r.TotalProviderNetAmount),
        M(r.TotalProviderFeesAmount), M(r.TotalRefundedAmount), M(r.TotalChargebackAmount),
        M(r.GrossDifferenceAmount), M(r.NetDifferenceAmount),
        r.TotalOrders, r.TotalPayments, r.TotalMatched, r.TotalDivergent,
        r.TotalMissingInProvider, r.TotalMissingInternally,
        r.FailureReason, r.CreatedAt, r.UpdatedAt);

    private static MoneyDto M(Store.Domain.ValueObjects.Money m) => new(m.Amount, m.Currency);
}

/// <summary>Item/divergência de uma execução de reconciliação (ADR-042).</summary>
public sealed record FinancialReconciliationItemDto(
    Guid Id,
    Guid RunId,
    Guid? OrderId,
    Guid? PaymentId,
    string Provider,
    string? ExternalPaymentId,
    string? ExternalOrderReference,
    MoneyDto? InternalAmount,
    MoneyDto? ProviderGrossAmount,
    MoneyDto? ProviderNetAmount,
    MoneyDto? ProviderFeeAmount,
    MoneyDto? ProviderRefundAmount,
    MoneyDto? ChargebackAmount,
    MoneyDto DifferenceAmount,
    PaymentStatus? InternalStatus,
    string? ProviderStatus,
    string? PaymentMethod,
    FinancialDivergenceType DivergenceType,
    FinancialDivergenceSeverity Severity,
    FinancialReconciliationItemStatus Status,
    DateTime? ReviewedAt,
    Guid? ReviewedByAdminUserId,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static FinancialReconciliationItemDto From(FinancialReconciliationItem i) => new(
        i.Id, i.RunId, i.OrderId, i.PaymentId, i.Provider, i.ExternalPaymentId, i.ExternalOrderReference,
        M(i.InternalAmount), M(i.ProviderGrossAmount), M(i.ProviderNetAmount), M(i.ProviderFeeAmount),
        M(i.ProviderRefundAmount), M(i.ChargebackAmount), M(i.DifferenceAmount)!,
        i.InternalStatus, i.ProviderStatus, i.PaymentMethod,
        i.DivergenceType, i.Severity, i.Status,
        i.ReviewedAt, i.ReviewedByAdminUserId, i.ReviewNote, i.CreatedAt, i.UpdatedAt);

    private static MoneyDto? M(Store.Domain.ValueObjects.Money? m) => m is null ? null : new MoneyDto(m.Amount, m.Currency);
}
