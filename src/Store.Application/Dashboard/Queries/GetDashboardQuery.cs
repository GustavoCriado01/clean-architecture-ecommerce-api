using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Dashboard.Dtos;

namespace Store.Application.Dashboard.Queries;

public sealed record GetDashboardQuery(DateTime? From = null, DateTime? To = null)
    : IQuery<DashboardDto>;

internal sealed class GetDashboardQueryHandler : IQueryHandler<GetDashboardQuery, DashboardDto>
{
    private const int TopLimit = 10;
    private const int LowStockThreshold = 5;
    private const int MonthlyGranularityThresholdDays = 92;
    private const string Currency = "BRL";

    private readonly IDashboardRepository _dashboard;
    private readonly IProductRepository _products;
    private readonly IDateTimeProvider _clock;

    public GetDashboardQueryHandler(
        IDashboardRepository dashboard,
        IProductRepository products,
        IDateTimeProvider clock)
    {
        _dashboard = dashboard;
        _products = products;
        _clock = clock;
    }

    public async Task<DashboardDto> HandleAsync(GetDashboardQuery query, CancellationToken cancellationToken)
    {
        var to = query.To ?? _clock.UtcNow;
        var from = query.From ?? to.AddDays(-30);
        if (from > to) (from, to) = (to, from);

        var length = to - from;
        var prevTo = from;
        var prevFrom = from - length;
        var byMonth = length.TotalDays > MonthlyGranularityThresholdDays;

        // --- KPIs + comparativo ---------------------------------------------
        var current = await _dashboard.GetTotalsAsync(from, to, cancellationToken);
        var previous = await _dashboard.GetTotalsAsync(prevFrom, prevTo, cancellationToken);

        var avgTicket = current.PaidOrders == 0 ? 0m : Math.Round(current.Revenue / current.PaidOrders, 2);
        var prevAvgTicket = previous.PaidOrders == 0 ? 0m : previous.Revenue / previous.PaidOrders;

        var summary = new DashboardSummaryDto(
            Revenue: current.Revenue,
            RevenueChangePct: Pct(current.Revenue, previous.Revenue),
            Orders: current.TotalOrders,
            OrdersChangePct: Pct(current.TotalOrders, previous.TotalOrders),
            AverageTicket: avgTicket,
            AverageTicketChangePct: Pct(avgTicket, prevAvgTicket),
            PayingCustomers: current.PayingCustomers,
            PayingCustomersChangePct: Pct(current.PayingCustomers, previous.PayingCustomers),
            Currency: Currency);

        // --- Séries / agregações --------------------------------------------
        var revenueSeries = (await _dashboard.GetRevenueSeriesAsync(from, to, byMonth, cancellationToken))
            .Select(b => new RevenuePointDto(
                byMonth ? b.Date.ToString("MM/yyyy") : b.Date.ToString("dd/MM"),
                b.Date,
                b.Revenue))
            .ToList();

        var ordersByStatus = (await _dashboard.GetOrdersByStatusAsync(from, to, cancellationToken))
            .Select(s => new OrderStatusCountDto(s.Status, s.Count))
            .ToList();

        var topProducts = await BuildTopProductsAsync(from, to, cancellationToken);

        var topCategories = (await _dashboard.GetTopCategoriesAsync(from, to, TopLimit, cancellationToken))
            .Select(c => new TopCategoryDto(
                c.CategoryId, c.Name, c.Orders, c.Revenue,
                current.Revenue == 0 ? 0m : Math.Round(c.Revenue / current.Revenue * 100, 1)))
            .ToList();

        var payments = await _dashboard.GetPaymentsAsync(from, to, cancellationToken);
        var inventory = await _dashboard.GetInventoryAsync(LowStockThreshold, cancellationToken);
        var coupons = await _dashboard.GetCouponsAsync(from, to, cancellationToken);

        var topCustomers = (await _dashboard.GetTopCustomersAsync(from, to, TopLimit, cancellationToken))
            .Select(c => new TopCustomerDto(c.CustomerId, c.Name, c.Orders, c.TotalSpent, c.LastPurchase))
            .ToList();

        return new DashboardDto(
            new DashboardPeriodDto(from, to),
            summary,
            byMonth ? "month" : "day",
            revenueSeries,
            ordersByStatus,
            topProducts,
            topCategories,
            new PaymentsSummaryDto(payments.Pending, payments.Approved, payments.Refunded, payments.Refused),
            new InventorySummaryDto(inventory.LowStock, inventory.OutOfStock, inventory.Reserved, inventory.Active),
            new CouponsSummaryDto(coupons.TimesUsed, coupons.Savings, coupons.TopCouponCode, coupons.TopCouponUses),
            topCustomers,
            HasData: current.TotalOrders > 0);
    }

    private async Task<List<TopProductDto>> BuildTopProductsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var rows = await _dashboard.GetTopProductsAsync(from, to, TopLimit, ct);
        var result = new List<TopProductDto>(rows.Count);
        foreach (var r in rows)
        {
            // Enriquecimento leve (≤10 itens) com SKU + imagem principal.
            var product = await _products.GetByIdAsync(r.ProductId, ct);
            result.Add(new TopProductDto(
                r.ProductId,
                r.Name,
                product?.Sku.Value ?? "—",
                product?.MainImage?.Url,
                r.QuantitySold,
                r.Revenue));
        }
        return result;
    }

    private static decimal? Pct(decimal current, decimal previous) =>
        previous == 0 ? null : Math.Round((current - previous) / previous * 100, 1);
}
