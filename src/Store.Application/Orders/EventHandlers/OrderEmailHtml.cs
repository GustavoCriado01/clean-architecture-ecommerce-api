using System.Net;
using System.Text;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;

namespace Store.Application.Orders.EventHandlers;

/// <summary>
/// Monta os blocos HTML de detalhe do pedido (tabela de itens + endereço de
/// entrega) injetados nos templates de e-mail via placeholders <c>*Html</c>.
/// Valores dinâmicos são HTML-escapados (anti-XSS). Cores neutras fixas — o
/// chrome white-label vem do layout mestre.
/// </summary>
internal static class OrderEmailHtml
{
    private const string Th = "padding:10px 12px; background:#f8fafc; font-size:11px; text-transform:uppercase; "
        + "letter-spacing:.04em; color:#64748b; border-bottom:1px solid #e8edf3;";
    private const string Td = "padding:10px 12px; border-bottom:1px solid #eef2f7; font-size:14px; color:#0f172a;";

    private static string Money(Money m) => $"R$ {m.Amount:F2}";

    public static string ItemsTableHtml(IReadOnlyCollection<OrderItem> items)
    {
        var sb = new StringBuilder();
        sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden; margin:0 0 12px;\">");
        sb.Append($"<tr><th align=\"left\" style=\"{Th}\">Produto</th>"
            + $"<th align=\"center\" style=\"{Th}\">Qtd</th>"
            + $"<th align=\"right\" style=\"{Th}\">Preço un.</th>"
            + $"<th align=\"right\" style=\"{Th}\">Subtotal</th></tr>");
        foreach (var i in items)
        {
            sb.Append("<tr>")
              .Append($"<td style=\"{Td}\">{WebUtility.HtmlEncode(i.ProductName)}</td>")
              .Append($"<td style=\"{Td} text-align:center;\">{i.Quantity}</td>")
              .Append($"<td style=\"{Td} text-align:right; color:#64748b;\">{Money(i.UnitPrice)}</td>")
              .Append($"<td style=\"{Td} text-align:right; font-weight:600;\">{Money(i.LineTotal)}</td>")
              .Append("</tr>");
        }
        sb.Append("</table>");
        return sb.ToString();
    }

    public static string ItemsText(IReadOnlyCollection<OrderItem> items) =>
        string.Join("\n", items.Select(i => $"- {i.ProductName} x{i.Quantity} — {Money(i.LineTotal)}"));

    // ADR-037 — destinatário e endereço vêm do SNAPSHOT do pedido (não do cliente atual).
    public static string AddressHtml(OrderAddressSnapshot a)
    {
        var line2 = string.IsNullOrWhiteSpace(a.Complement)
            ? WebUtility.HtmlEncode($"{a.Neighborhood}")
            : WebUtility.HtmlEncode($"{a.Complement} · {a.Neighborhood}");
        return "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"margin:0 0 12px; background:#f8fafc; border:1px solid #e8edf3; border-radius:10px;\"><tr><td "
            + "style=\"padding:14px 16px; font-size:14px; line-height:1.6; color:#334155;\">"
            + $"<strong>{WebUtility.HtmlEncode(a.RecipientName)}</strong><br>"
            + $"{WebUtility.HtmlEncode($"{a.Street}, {a.Number}")}<br>"
            + $"{line2}<br>"
            + $"{WebUtility.HtmlEncode($"{a.City} - {a.State}")}<br>"
            + $"CEP {WebUtility.HtmlEncode(a.ZipCode)}"
            + "</td></tr></table>";
    }

    public static string AddressText(OrderAddressSnapshot a)
    {
        var complement = string.IsNullOrWhiteSpace(a.Complement) ? "" : $" ({a.Complement})";
        return $"{a.RecipientName}\n{a.Street}, {a.Number}{complement}\n{a.Neighborhood}\n{a.City} - {a.State}\nCEP {a.ZipCode}";
    }
}
