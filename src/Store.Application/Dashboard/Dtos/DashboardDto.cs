using Store.Domain.Orders;

namespace Store.Application.Dashboard.Dtos;

/// <summary>Payload único do dashboard executivo (uma chamada alimenta tudo).</summary>
public sealed record DashboardDto(
    DashboardPeriodDto Period,
    DashboardSummaryDto Summary,
    string RevenueGranularity, // "day" | "month"
    IReadOnlyList<RevenuePointDto> RevenueSeries,
    IReadOnlyList<OrderStatusCountDto> OrdersByStatus,
    IReadOnlyList<TopProductDto> TopProducts,
    IReadOnlyList<TopCategoryDto> TopCategories,
    PaymentsSummaryDto Payments,
    InventorySummaryDto Inventory,
    CouponsSummaryDto Coupons,
    IReadOnlyList<TopCustomerDto> TopCustomers,
    bool HasData);

public sealed record DashboardPeriodDto(DateTime From, DateTime To);

/// <summary>KPIs com comparativo (% vs período anterior; null quando sem base).</summary>
public sealed record DashboardSummaryDto(
    decimal Revenue,
    decimal? RevenueChangePct,
    int Orders,
    decimal? OrdersChangePct,
    decimal AverageTicket,
    decimal? AverageTicketChangePct,
    int PayingCustomers,
    decimal? PayingCustomersChangePct,
    string Currency);

public sealed record RevenuePointDto(string Label, DateTime Date, decimal Revenue);

public sealed record OrderStatusCountDto(OrderStatus Status, int Count);

public sealed record TopProductDto(
    Guid ProductId,
    string Name,
    string Sku,
    string? ImageUrl,
    int QuantitySold,
    decimal Revenue);

public sealed record TopCategoryDto(
    Guid CategoryId,
    string Name,
    int Orders,
    decimal Revenue,
    decimal SharePct);

public sealed record PaymentsSummaryDto(int Pending, int Approved, int Refunded, int Refused);

public sealed record InventorySummaryDto(
    int LowStock,
    int OutOfStock,
    int Reserved,
    int Active);

public sealed record CouponsSummaryDto(
    int TimesUsed,
    decimal Savings,
    string? TopCouponCode,
    int TopCouponUses);

public sealed record TopCustomerDto(
    Guid CustomerId,
    string Name,
    int Orders,
    decimal TotalSpent,
    DateTime LastPurchase);
