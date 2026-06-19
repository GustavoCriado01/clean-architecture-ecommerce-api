using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Notifications;

namespace Store.Application.Reports;

/// <summary>
/// Job idempotente: lista produtos com estoque <= threshold e envia o
/// relatório diário ao admin. Se não houver produtos ou endereço de admin
/// configurado, registra um log e termina sem enviar.
/// </summary>
internal sealed class LowStockReportService : ILowStockReportService
{
    private readonly IProductRepository _products;
    private readonly IEmailDispatcher _email;
    private readonly EmailNotificationOptions _options;
    private readonly ILogger<LowStockReportService> _logger;

    public LowStockReportService(
        IProductRepository products,
        IEmailDispatcher email,
        IOptions<EmailNotificationOptions> options,
        ILogger<LowStockReportService> logger)
    {
        _products = products;
        _email = email;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RunAsync(int threshold, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.AdminAddress))
        {
            _logger.LogInformation("LowStockReport: Email:AdminAddress não configurado — job ignorado.");
            return;
        }

        var page = new PaginationRequest(1, 200);
        var products = await _products.SearchAsync(
            term: null,
            categoryId: null,
            isActive: true,
            pagination: page,
            cancellationToken: cancellationToken);

        var low = products.Items
            .Where(p => p.Stock <= threshold)
            .OrderBy(p => p.Stock)
            .ToList();

        if (low.Count == 0)
        {
            _logger.LogInformation("LowStockReport: nenhum produto abaixo de {Threshold}.", threshold);
            return;
        }

        // itemsHtml é injetado raw no template (chave *Html) — escapamos os
        // valores dinâmicos aqui para evitar XSS via nome/SKU de produto.
        const string Th = "padding:10px 12px; background:#f8fafc; font-size:11px; "
            + "text-transform:uppercase; letter-spacing:.04em; color:#64748b; border-bottom:1px solid #e8edf3;";
        const string Td = "padding:10px 12px; border-bottom:1px solid #eef2f7; font-size:14px; color:#0f172a;";

        var rows = string.Concat(low.Select(p =>
        {
            var name = WebUtility.HtmlEncode(p.Name);
            var sku = WebUtility.HtmlEncode(p.Sku.Value);
            var critical = p.Stock == 0;
            var bg = critical ? "#fee2e2" : "#fef3c7";
            var fg = critical ? "#b91c1c" : "#92400e";
            return "<tr>"
                + $"<td style=\"{Td}\">{name}</td>"
                + $"<td style=\"{Td} color:#64748b; font-size:13px;\">{sku}</td>"
                + $"<td style=\"{Td} text-align:right;\"><span style=\"display:inline-block; padding:2px 10px; "
                + $"border-radius:999px; font-size:13px; font-weight:700; background:{bg}; color:{fg};\">{p.Stock}</span></td>"
                + "</tr>";
        }));

        var itemsHtml =
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden; margin:0 0 8px;\">"
            + $"<tr><th align=\"left\" style=\"{Th}\">Produto</th>"
            + $"<th align=\"left\" style=\"{Th}\">SKU</th>"
            + $"<th align=\"right\" style=\"{Th}\">Estoque</th></tr>"
            + rows + "</table>";

        var itemsText = string.Join("\n", low.Select(p =>
            $"- {p.Name} (SKU {p.Sku.Value}) — estoque {p.Stock}"));

        var model = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["threshold"] = threshold.ToString(),
            ["itemsHtml"] = itemsHtml,
            ["itemsText"] = itemsText,
        };

        await _email.EnqueueAsync("admin.low_stock_daily", _options.AdminAddress!, model, correlationId: null, cancellationToken);
        _logger.LogInformation("LowStockReport: enviado com {Count} produtos.", low.Count);
    }
}
