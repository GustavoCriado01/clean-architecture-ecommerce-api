using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Store.Application;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Notifications;
using Store.Application.Reports;
using Store.Domain.Orders;

namespace Store.UnitTests.Application.Reports;

public sealed class CommercialSummaryServiceTests
{
    // Regressão: o resumo comercial deve usar o DIA COMERCIAL no fuso de Brasília,
    // não o dia UTC. O cron roda às 22h BRT (= 01h UTC do dia seguinte); usar o dia
    // UTC consultava a data errada e reportava "nenhuma venda".
    [Fact]
    public async Task RunAsync_QueriesBrazilBusinessDay_NotUtcDay()
    {
        var orders = Substitute.For<IOrderRepository>();
        var email = Substitute.For<IEmailDispatcher>();
        var clock = Substitute.For<IDateTimeProvider>();

        // 2026-06-05 01:00 UTC == 2026-06-04 22:00 em Brasília (UTC-3).
        clock.UtcNow.Returns(new DateTime(2026, 6, 5, 1, 0, 0, DateTimeKind.Utc));

        OrderFilters? captured = null;
        orders
            .SearchAsync(Arg.Do<OrderFilters>(f => captured = f), Arg.Any<PaginationRequest>(), Arg.Any<CancellationToken>())
            .Returns(PagedResult<Order>.Empty(1, 500));

        IDictionary<string, string>? model = null;
        email
            .EnqueueAsync(
                "admin.commercial_summary_daily",
                Arg.Any<string>(),
                Arg.Do<IDictionary<string, string>>(m => model = m),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddLogging();
        services.AddSingleton(orders);
        services.AddSingleton(email);
        services.AddSingleton(clock);
        services.Configure<EmailNotificationOptions>(o =>
        {
            o.AdminAddress = "admin@store.local";
            o.ReportingTimeZoneId = "America/Sao_Paulo";
        });

        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<ICommercialSummaryService>();

        await service.RunAsync(CancellationToken.None);

        captured.Should().NotBeNull();
        // Janela = dia comercial 2026-06-04 BRT, convertido para UTC (BRT = UTC-3).
        captured!.DateFrom.Should().Be(new DateTime(2026, 6, 4, 3, 0, 0, DateTimeKind.Utc));
        captured.DateTo.Should().Be(new DateTime(2026, 6, 5, 2, 59, 59, DateTimeKind.Utc));
        // A data exibida no e-mail é o dia comercial local, não o dia UTC.
        model.Should().NotBeNull();
        model!["date"].Should().Be("2026-06-04");
    }
}
