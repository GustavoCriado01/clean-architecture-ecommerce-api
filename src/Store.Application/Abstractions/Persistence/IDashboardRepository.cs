using Store.Domain.Orders;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Agregações do dashboard executivo. TODA a agregação acontece no banco
/// (GROUP BY/SUM/COUNT/AVG) — nada de carregar listas grandes para somar em
/// memória. Implementação em Store.Infrastructure.
/// </summary>
public interface IDashboardRepository
{
    Task<DashboardTotals> GetTotalsAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardRevenueBucket>> GetRevenueSeriesAsync(
        DateTime from, DateTime to, bool byMonth, CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardStatusCount>> GetOrdersByStatusAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardTopProduct>> GetTopProductsAsync(
        DateTime from, DateTime to, int limit, CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardTopCategory>> GetTopCategoriesAsync(
        DateTime from, DateTime to, int limit, CancellationToken cancellationToken);

    Task<DashboardPaymentsCounts> GetPaymentsAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    Task<DashboardInventoryCounts> GetInventoryAsync(int lowStockThreshold, CancellationToken cancellationToken);

    Task<DashboardCouponUsage> GetCouponsAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    Task<IReadOnlyList<DashboardTopCustomer>> GetTopCustomersAsync(
        DateTime from, DateTime to, int limit, CancellationToken cancellationToken);
}

public sealed record DashboardTotals(decimal Revenue, int PaidOrders, int TotalOrders, int PayingCustomers);
public sealed record DashboardRevenueBucket(DateTime Date, decimal Revenue);
public sealed record DashboardStatusCount(OrderStatus Status, int Count);
public sealed record DashboardTopProduct(Guid ProductId, string Name, int QuantitySold, decimal Revenue);
public sealed record DashboardTopCategory(Guid CategoryId, string Name, int Orders, decimal Revenue);
public sealed record DashboardPaymentsCounts(int Pending, int Approved, int Refunded, int Refused);
public sealed record DashboardInventoryCounts(int LowStock, int OutOfStock, int Reserved, int Active);
public sealed record DashboardCouponUsage(int TimesUsed, decimal Savings, string? TopCouponCode, int TopCouponUses);
public sealed record DashboardTopCustomer(Guid CustomerId, string Name, int Orders, decimal TotalSpent, DateTime LastPurchase);
