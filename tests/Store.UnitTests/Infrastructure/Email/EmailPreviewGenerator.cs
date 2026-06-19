using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Notifications;
using Store.Infrastructure.Email;

namespace Store.UnitTests.Infrastructure.Email;

/// <summary>
/// Gera previews HTML reais dos templates em <c>docs/email-previews/</c>, abrindo
/// em qualquer navegador para inspeção visual/QA. Não é um teste de regressão —
/// apenas materializa a saída do <see cref="HtmlEmailComposer"/> com dados de
/// exemplo. Roda junto da suíte (rápido) e mantém os previews em dia.
/// </summary>
public sealed class EmailPreviewGenerator
{
    private static readonly DateTime Now = new(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Generate_HtmlPreviews_ForDocumentation()
    {
        var outDir = Path.Combine(FindRepoRoot(), "docs", "email-previews");
        Directory.CreateDirectory(outDir);

        // Marca de exemplo (NÃO é marca fixa do sistema — só ilustra o white-label).
        var branding = new StoreBrandingOptions
        {
            StoreName = "Minha Loja Demo",
            PrimaryColor = "#2563eb",
            SecondaryColor = "#0f172a",
            SupportEmail = "suporte@minhaloja.example",
            SupportPhone = "(11) 4000-0000",
            WebsiteUrl = "https://minhaloja.example",
        };
        var composer = new HtmlEmailComposer(Clock());

        var sampleItemsHtml =
            "<table role=\"presentation\" width=\"100%\" style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden;\">"
            + "<tr><th align=\"left\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Produto</th>"
            + "<th align=\"left\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">SKU</th>"
            + "<th align=\"right\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Estoque</th></tr>"
            + "<tr><td style=\"padding:10px 12px; border-top:1px solid #eef2f7;\">Camiseta Básica</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; color:#64748b;\">CAM-001</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right;\">"
            + "<span style=\"padding:2px 10px; border-radius:999px; background:#fee2e2; color:#b91c1c; font-weight:700;\">0</span></td></tr>"
            + "<tr><td style=\"padding:10px 12px; border-top:1px solid #eef2f7;\">Caneca Cerâmica</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; color:#64748b;\">CAN-014</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right;\">"
            + "<span style=\"padding:2px 10px; border-radius:999px; background:#fef3c7; color:#92400e; font-weight:700;\">3</span></td></tr></table>";

        var sampleBodyHtml =
            "<table role=\"presentation\" width=\"100%\" style=\"margin:0 0 18px;\"><tr>"
            + "<td width=\"50%\" style=\"padding:6px;\"><table width=\"100%\"><tr><td style=\"background:#f8fafc; border:1px solid #e8edf3; border-radius:10px; padding:14px 16px;\">"
            + "<div style=\"font-size:11px; color:#64748b;\">PEDIDOS</div><div style=\"font-size:22px; font-weight:700; color:#2563eb;\">12</div></td></tr></table></td>"
            + "<td width=\"50%\" style=\"padding:6px;\"><table width=\"100%\"><tr><td style=\"background:#f8fafc; border:1px solid #e8edf3; border-radius:10px; padding:14px 16px;\">"
            + "<div style=\"font-size:11px; color:#64748b;\">FATURAMENTO</div><div style=\"font-size:22px; font-weight:700; color:#16a34a;\">BRL 3.480,00</div></td></tr></table></td></tr></table>";

        var sampleCartItemsHtml =
            "<table role=\"presentation\" width=\"100%\" style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden; margin:0 0 12px;\">"
            + "<tr><th align=\"left\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Produto</th>"
            + "<th align=\"center\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Qtd</th>"
            + "<th align=\"right\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Preço un.</th>"
            + "<th align=\"right\" style=\"padding:10px 12px; background:#f8fafc; font-size:11px; color:#64748b;\">Subtotal</th></tr>"
            + "<tr><td style=\"padding:10px 12px; border-top:1px solid #eef2f7;\">Camiseta Básica</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:center;\">2</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right; color:#64748b;\">R$ 79,90</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right; font-weight:600;\">R$ 159,80</td></tr>"
            + "<tr><td style=\"padding:10px 12px; border-top:1px solid #eef2f7;\">Caneca Cerâmica</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:center;\">1</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right; color:#64748b;\">R$ 130,10</td>"
            + "<td style=\"padding:10px 12px; border-top:1px solid #eef2f7; text-align:right; font-weight:600;\">R$ 130,10</td></tr></table>";

        var samples = new (string Template, string Title, Dictionary<string, string> Model)[]
        {
            (Find("customer.account.email_confirmation"), "Confirme seu e-mail",
                M(("customerName", "Maria"), ("code", "145314"))),
            (Find("customer.account.password_reset"), "Redefinição de senha",
                M(("customerName", "Maria"), ("code", "920183"))),
            (Find("customer.order.created"), "Pedido ORD-2048 recebido",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"), ("total", "289,90"))),
            (Find("customer.order.payment_confirmed"), "Pagamento confirmado",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"), ("total", "289,90"))),
            (Find("customer.order.preparing"), "Pedido em preparação",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"))),
            (Find("customer.order.shipped"), "Pedido enviado",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"), ("trackingCode", "BR123456789BR"))),
            (Find("customer.order.delivered"), "Pedido entregue",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"))),
            (Find("customer.order.cancelled"), "Pedido cancelado",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"), ("reason", "Pagamento não aprovado"))),
            (Find("customer.order.refunded"), "Reembolso realizado",
                M(("customerName", "Maria"), ("orderNumber", "ORD-2048"), ("total", "289,90"))),
            (Find("admin.sale.created"), "Nova venda",
                M(("orderNumber", "ORD-2048"), ("customerName", "Maria Souza"), ("total", "289,90"))),
            (Find("admin.low_stock_daily"), "Estoque baixo",
                M(("threshold", "5"), ("itemsHtml", sampleItemsHtml))),
            (Find("admin.commercial_summary_daily"), "Resumo comercial",
                M(("date", "2026-06-02"), ("bodyHtml", sampleBodyHtml))),
            (Find("customer.cart.abandoned"), "Você esqueceu alguns produtos no carrinho",
                M(("customerName", "Maria"), ("recoveryToken", "demo-token-abc123"),
                  ("itemCount", "3"), ("subtotal", "289,90"), ("itemsHtml", sampleCartItemsHtml))),
        };

        var index = new System.Text.StringBuilder("<!doctype html><meta charset=utf-8><h1>Email previews</h1><ul>");
        foreach (var (template, title, model) in samples)
        {
            var key = EmailTemplateSeed.All.First(t => t.HtmlBody == template).Key;
            var html = composer.Compose(template, model, title, branding);
            File.WriteAllText(Path.Combine(outDir, key + ".html"), html);
            index.Append($"<li><a href=\"{key}.html\">{key}</a> — {title}</li>");
        }
        index.Append("</ul>");
        File.WriteAllText(Path.Combine(outDir, "index.html"), index.ToString());

        Directory.GetFiles(outDir, "*.html").Should().NotBeEmpty();
    }

    private static IDateTimeProvider Clock()
    {
        var c = Substitute.For<IDateTimeProvider>();
        c.UtcNow.Returns(Now);
        return c;
    }

    private static string Find(string key) => EmailTemplateSeed.All.First(t => t.Key == key).HtmlBody;

    private static Dictionary<string, string> M(params (string K, string V)[] pairs)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in pairs) d[k] = v;
        return d;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Store.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? Directory.GetCurrentDirectory();
    }
}
