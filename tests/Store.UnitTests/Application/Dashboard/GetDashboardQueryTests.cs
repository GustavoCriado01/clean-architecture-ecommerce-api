using Store.Application.Abstractions.Persistence;
using Store.Application.Dashboard.Dtos;
using Store.Application.Dashboard.Queries;

namespace Store.UnitTests.Application.Dashboard;

public sealed class GetDashboardQueryTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public GetDashboardQueryTests()
    {
        // Defaults não-nulos para todos os agregados não exercitados no teste.
        _host.Dashboard.GetRevenueSeriesAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<DashboardRevenueBucket>)new List<DashboardRevenueBucket>());
        _host.Dashboard.GetOrdersByStatusAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<DashboardStatusCount>)new List<DashboardStatusCount>());
        _host.Dashboard.GetTopProductsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<DashboardTopProduct>)new List<DashboardTopProduct>());
        _host.Dashboard.GetTopCategoriesAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<DashboardTopCategory>)new List<DashboardTopCategory>());
        _host.Dashboard.GetPaymentsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardPaymentsCounts(0, 0, 0, 0));
        _host.Dashboard.GetInventoryAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardInventoryCounts(0, 0, 0, 0));
        _host.Dashboard.GetCouponsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardCouponUsage(0, 0m, null, 0));
        _host.Dashboard.GetTopCustomersAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<DashboardTopCustomer>)new List<DashboardTopCustomer>());
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task ComputesKpisAndComparisonVsPreviousPeriod()
    {
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc);
        var prevFrom = from - (to - from);

        _host.Dashboard.GetTotalsAsync(from, to, Arg.Any<CancellationToken>())
            .Returns(new DashboardTotals(Revenue: 1000m, PaidOrders: 10, TotalOrders: 12, PayingCustomers: 8));
        _host.Dashboard.GetTotalsAsync(prevFrom, from, Arg.Any<CancellationToken>())
            .Returns(new DashboardTotals(Revenue: 500m, PaidOrders: 5, TotalOrders: 6, PayingCustomers: 4));

        var handler = _host.QueryHandler<GetDashboardQuery, DashboardDto>();
        var dto = await handler.HandleAsync(new GetDashboardQuery(from, to), default);

        dto.Summary.Revenue.Should().Be(1000m);
        dto.Summary.RevenueChangePct.Should().Be(100m);         // (1000-500)/500
        dto.Summary.Orders.Should().Be(12);
        dto.Summary.OrdersChangePct.Should().Be(100m);          // (12-6)/6
        dto.Summary.AverageTicket.Should().Be(100m);            // 1000/10
        dto.Summary.AverageTicketChangePct.Should().Be(0m);     // 100 vs 100
        dto.Summary.PayingCustomers.Should().Be(8);
        dto.RevenueGranularity.Should().Be("day");
        dto.HasData.Should().BeTrue();
    }

    [Fact]
    public async Task NoData_ReturnsHasDataFalse()
    {
        _host.Dashboard.GetTotalsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardTotals(0m, 0, 0, 0));

        var handler = _host.QueryHandler<GetDashboardQuery, DashboardDto>();
        var dto = await handler.HandleAsync(new GetDashboardQuery(), default);

        dto.HasData.Should().BeFalse();
        dto.Summary.Revenue.Should().Be(0m);
        dto.Summary.RevenueChangePct.Should().BeNull(); // sem base anterior
        dto.Summary.AverageTicket.Should().Be(0m);
    }

    [Fact]
    public async Task LongRange_UsesMonthlyGranularity()
    {
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        _host.Dashboard.GetTotalsAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new DashboardTotals(0m, 0, 0, 0));

        var handler = _host.QueryHandler<GetDashboardQuery, DashboardDto>();
        var dto = await handler.HandleAsync(new GetDashboardQuery(from, to), default);

        dto.RevenueGranularity.Should().Be("month");
    }
}
