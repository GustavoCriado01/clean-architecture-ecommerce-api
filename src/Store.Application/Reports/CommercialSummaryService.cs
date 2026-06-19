using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Notifications;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;

namespace Store.Application.Reports;

/// <summary>
/// Resumo comercial do dia: agrega pedidos do intervalo [00:00, 23:59:59]
/// UTC do dia atual e envia um e-mail para o admin com totais por status +
/// valor vendido total.
/// </summary>
internal sealed class CommercialSummaryService : ICommercialSummaryService
{
    private readonly IOrderRepository _orders;
    private readonly IEmailDispatcher _email;
    private readonly IDateTimeProvider _clock;
    private readonly EmailNotificationOptions _options;
    private readonly ILogger<CommercialSummaryService> _logger;

    public CommercialSummaryService(
        IOrderRepository orders,
        IEmailDispatcher email,
        IDateTimeProvider clock,
        IOptions<EmailNotificationOptions> options,
        ILogger<CommercialSummaryService> logger)
    {
        _orders = orders;
        _email = email;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.AdminAddress))
        {
            _logger.LogInformation("CommercialSummary: Email:AdminAddress não configurado — job ignorado.");
            return;
        }

        // O "dia" é o dia comercial no fuso do negócio (default Brasília), não o
        // dia UTC. O cron roda às 22h BRT (= 01h UTC do dia seguinte); usar o dia
        // UTC consultaria a data errada e reportaria zero vendas. Convertemos o
        // dia local para UTC, pois CreatedAt é persistido em UTC.
        var tz = ResolveTimeZone(_options.ReportingTimeZoneId);
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, tz);
        var startLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, 0, 0, 0, DateTimeKind.Unspecified);
        var startOfDay = TimeZoneInfo.ConvertTimeToUtc(startLocal, tz);
        var endOfDay = TimeZoneInfo.ConvertTimeToUtc(startLocal.AddDays(1), tz).AddSeconds(-1);
        var filters = new OrderFilters(DateFrom: startOfDay, DateTo: endOfDay);

        var result = await _orders.SearchAsync(filters, new PaginationRequest(1, 500), cancellationToken);
        var todays = result.Items.ToList();

        if (todays.Count == 0)
        {
            _logger.LogInformation("CommercialSummary: nenhum pedido hoje.");
            // Mesmo sem pedidos, manda o resumo zerado.
        }

        var counts = todays.GroupBy(o => o.Status)
            .ToDictionary(g => g.Key, g => g.Count());
        var totalRevenue = todays
            .Where(o => o.Status is OrderStatus.Paid or OrderStatus.Preparing or OrderStatus.Shipped or OrderStatus.Delivered)
            .Aggregate(Money.Zero("BRL"), (acc, o) => o.Total.Currency == acc.Currency ? acc.Add(o.Total) : acc);

        var statusCards = new (string Label, OrderStatus Status)[]
        {
            ("Pagos", OrderStatus.Paid),
            ("Preparando", OrderStatus.Preparing),
            ("Enviados", OrderStatus.Shipped),
            ("Entregues", OrderStatus.Delivered),
            ("Cancelados", OrderStatus.Canceled),
        };
        int CountOf(OrderStatus s) => counts.TryGetValue(s, out var c) ? c : 0;

        var statusLine = string.Join("\n", statusCards.Select(s => $"- {s.Label}: {CountOf(s.Status)}"));
        var revenueText = $"{totalRevenue.Currency} {totalRevenue.Amount:F2}";

        // ---- Versão texto-plano ------------------------------------------
        var productsAgg = todays.SelectMany(o => o.Items)
            .GroupBy(i => i.ProductName)
            .Select(g => (Name: g.Key, Qty: g.Sum(i => i.Quantity)))
            .OrderByDescending(x => x.Qty)
            .ToList();
        var productsText = productsAgg.Count == 0
            ? "(nenhum)"
            : string.Join("\n", productsAgg.Select(p => $"- {p.Name} ({p.Qty})"));
        var bodyText =
            $"Pedidos: {todays.Count}\nFaturamento: {revenueText}\n\nStatus:\n{statusLine}\n\nProdutos vendidos:\n{productsText}";

        // ---- Dashboard HTML ----------------------------------------------
        var bodyHtml = todays.Count == 0
            ? CommercialSummaryHtml.EmptyState()
            : CommercialSummaryHtml.Dashboard(
                ordersCount: todays.Count,
                revenue: revenueText,
                statusCounts: statusCards.Select(s => (s.Label, CountOf(s.Status))).ToList(),
                products: productsAgg);

        var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["date"] = startLocal.ToString("yyyy-MM-dd"),
            ["bodyHtml"] = bodyHtml,
            ["bodyText"] = bodyText,
        };

        await _email.EnqueueAsync("admin.commercial_summary_daily", _options.AdminAddress!, model, correlationId: null, cancellationToken);
        _logger.LogInformation("CommercialSummary: enviado ({Count} pedidos no dia).", todays.Count);
    }

    /// <summary>
    /// Resolve o fuso configurado, tolerando nomes IANA (Linux) e Windows.
    /// Em último caso cai em UTC para não derrubar o job.
    /// </summary>
    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        foreach (var candidate in new[] { id, "America/Sao_Paulo", "E. South America Standard Time" })
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            try { return TimeZoneInfo.FindSystemTimeZoneById(candidate); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Utc;
    }
}
