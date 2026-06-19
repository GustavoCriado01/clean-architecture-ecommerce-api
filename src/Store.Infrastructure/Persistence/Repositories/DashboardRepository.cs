using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Inventory;
using Store.Domain.Orders;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

/// <summary>
/// Agregações do dashboard via EF/SQL (GROUP BY/SUM/COUNT). O anchor temporal é
/// sempre <c>Order.CreatedAt</c> (pagamentos usam <c>Payment.CreatedAt</c>).
/// "Receita" considera pedidos pagos ou além (Paid → Delivered).
/// </summary>
internal sealed class DashboardRepository : IDashboardRepository
{
    private static readonly OrderStatus[] PaidStatuses =
    {
        OrderStatus.Paid,
        OrderStatus.Preparing,
        OrderStatus.AwaitingInvoice,
        OrderStatus.InvoiceIssued,
        OrderStatus.Shipped,
        OrderStatus.Delivered,
    };

    private readonly StoreDbContext _db;

    public DashboardRepository(StoreDbContext db)
    {
        _db = db;
    }

    private IQueryable<Order> PaidOrders(DateTime from, DateTime to) =>
        _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to && PaidStatuses.Contains(o.Status));

    public async Task<DashboardTotals> GetTotalsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var paid = PaidOrders(from, to);
        var revenue = await paid.SumAsync(o => (decimal?)o.Total.Amount, ct) ?? 0m;
        var paidOrders = await paid.CountAsync(ct);
        var payingCustomers = await paid.Select(o => o.CustomerId).Distinct().CountAsync(ct);
        var totalOrders = await _db.Orders.AsNoTracking()
            .CountAsync(o => o.CreatedAt >= from && o.CreatedAt <= to, ct);
        return new DashboardTotals(revenue, paidOrders, totalOrders, payingCustomers);
    }

    public async Task<IReadOnlyList<DashboardRevenueBucket>> GetRevenueSeriesAsync(
        DateTime from, DateTime to, bool byMonth, CancellationToken ct)
    {
        var paid = PaidOrders(from, to);
        if (byMonth)
        {
            var rows = await paid
                .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Revenue = g.Sum(o => o.Total.Amount) })
                .ToListAsync(ct);
            return rows
                .Select(r => new DashboardRevenueBucket(new DateTime(r.Year, r.Month, 1, 0, 0, 0, DateTimeKind.Utc), r.Revenue))
                .OrderBy(x => x.Date)
                .ToList();
        }

        var daily = await paid
            .GroupBy(o => new { o.CreatedAt.Year, o.CreatedAt.Month, o.CreatedAt.Day })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, Revenue = g.Sum(o => o.Total.Amount) })
            .ToListAsync(ct);
        return daily
            .Select(r => new DashboardRevenueBucket(new DateTime(r.Year, r.Month, r.Day, 0, 0, 0, DateTimeKind.Utc), r.Revenue))
            .OrderBy(x => x.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<DashboardStatusCount>> GetOrdersByStatusAsync(
        DateTime from, DateTime to, CancellationToken ct)
    {
        var rows = await _db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= from && o.CreatedAt <= to)
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return rows.Select(r => new DashboardStatusCount(r.Status, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<DashboardTopProduct>> GetTopProductsAsync(
        DateTime from, DateTime to, int limit, CancellationToken ct)
    {
        var rows = await PaidOrders(from, to)
            .SelectMany(o => o.Items)
            .GroupBy(i => new { i.ProductId, i.ProductName })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductName,
                Qty = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.UnitPrice.Amount * x.Quantity),
            })
            .OrderByDescending(x => x.Qty)
            .Take(limit)
            .ToListAsync(ct);

        return rows
            .Select(r => new DashboardTopProduct(r.ProductId, r.ProductName, r.Qty, r.Revenue))
            .ToList();
    }

    public async Task<IReadOnlyList<DashboardTopCategory>> GetTopCategoriesAsync(
        DateTime from, DateTime to, int limit, CancellationToken ct)
    {
        var rows = await PaidOrders(from, to)
            .SelectMany(o => o.Items, (o, i) => new { OrderId = o.Id, Item = i })
            .Join(_db.Products.AsNoTracking(), x => x.Item.ProductId, p => p.Id,
                (x, p) => new { x.OrderId, x.Item, p.CategoryId })
            .Join(_db.Categories.AsNoTracking(), x => x.CategoryId, c => c.Id,
                (x, c) => new { x.OrderId, x.Item, CatId = c.Id, CatName = c.Name })
            .GroupBy(x => new { x.CatId, x.CatName })
            .Select(g => new
            {
                CategoryId = g.Key.CatId,
                Name = g.Key.CatName,
                Orders = g.Select(y => y.OrderId).Distinct().Count(),
                Revenue = g.Sum(y => y.Item.UnitPrice.Amount * y.Item.Quantity),
            })
            .OrderByDescending(x => x.Revenue)
            .Take(limit)
            .ToListAsync(ct);

        return rows
            .Select(r => new DashboardTopCategory(r.CategoryId, r.Name, r.Orders, r.Revenue))
            .ToList();
    }

    public async Task<DashboardPaymentsCounts> GetPaymentsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var rows = await _db.Payments.AsNoTracking()
            .Where(p => p.CreatedAt >= from && p.CreatedAt <= to)
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int Count(PaymentStatus s) => rows.FirstOrDefault(r => r.Status == s)?.Count ?? 0;
        return new DashboardPaymentsCounts(
            Count(PaymentStatus.Pending),
            Count(PaymentStatus.Approved),
            Count(PaymentStatus.Refunded),
            Count(PaymentStatus.Refused));
    }

    public async Task<DashboardInventoryCounts> GetInventoryAsync(int lowStockThreshold, CancellationToken ct)
    {
        // Catálogo (id/stock/ativo) — conjunto naturalmente pequeno.
        var products = await _db.Products.AsNoTracking()
            .Select(p => new { p.Id, p.Stock, p.IsActive })
            .ToListAsync(ct);

        var reserved = await _db.InventoryReservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Active)
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Reserved = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);
        var reservedMap = reserved.ToDictionary(x => x.ProductId, x => x.Reserved);

        var active = products.Count(p => p.IsActive);
        var reservedProducts = reservedMap.Count(kv => kv.Value > 0);

        var low = 0;
        var outOfStock = 0;
        foreach (var p in products)
        {
            var available = p.Stock - (reservedMap.TryGetValue(p.Id, out var r) ? r : 0);
            if (available <= 0) outOfStock++;
            else if (available <= lowStockThreshold) low++;
        }

        return new DashboardInventoryCounts(low, outOfStock, reservedProducts, active);
    }

    public async Task<DashboardCouponUsage> GetCouponsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var used = PaidOrders(from, to).Where(o => o.CouponCode != null);
        var timesUsed = await used.CountAsync(ct);
        var savings = await used.SumAsync(o => (decimal?)o.Discount.Amount, ct) ?? 0m;
        var top = await used
            .GroupBy(o => o.CouponCode!)
            .Select(g => new { Code = g.Key, Uses = g.Count() })
            .OrderByDescending(x => x.Uses)
            .FirstOrDefaultAsync(ct);

        return new DashboardCouponUsage(timesUsed, savings, top?.Code, top?.Uses ?? 0);
    }

    public async Task<IReadOnlyList<DashboardTopCustomer>> GetTopCustomersAsync(
        DateTime from, DateTime to, int limit, CancellationToken ct)
    {
        var rows = await PaidOrders(from, to)
            .GroupBy(o => o.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Orders = g.Count(),
                Total = g.Sum(o => o.Total.Amount),
                Last = g.Max(o => o.CreatedAt),
            })
            .OrderByDescending(x => x.Total)
            .Take(limit)
            .ToListAsync(ct);

        var ids = rows.Select(r => r.CustomerId).ToList();
        var names = await _db.Customers.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(ct);
        var nameMap = names.ToDictionary(x => x.Id, x => x.Name);

        return rows
            .Select(r => new DashboardTopCustomer(
                r.CustomerId,
                nameMap.TryGetValue(r.CustomerId, out var n) ? n : "—",
                r.Orders,
                r.Total,
                r.Last))
            .ToList();
    }
}
