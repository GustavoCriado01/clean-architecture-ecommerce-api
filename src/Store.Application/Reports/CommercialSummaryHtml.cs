using System.Net;
using System.Text;

namespace Store.Application.Reports;

/// <summary>
/// Monta o HTML do dashboard do resumo comercial (cards + tabela de produtos).
/// É injetado raw no template via placeholder <c>{bodyHtml}</c>, então todos os
/// valores dinâmicos são HTML-escapados aqui. Cores são neutras/fixas: este é
/// um e-mail interno de admin, não a vitrine white-label do cliente.
/// </summary>
internal static class CommercialSummaryHtml
{
    private const string CardTd = "padding:6px;";
    private const string CardBox = "background:#f8fafc; border:1px solid #e8edf3; border-radius:10px; padding:14px 16px;";
    private const string CardLabel = "font-size:11px; color:#64748b; text-transform:uppercase; letter-spacing:.04em;";

    public static string EmptyState() =>
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr><td align=\"center\" "
        + "style=\"background:#f8fafc; border:1px dashed #cbd5e1; border-radius:12px; padding:40px 24px;\">"
        + "<div style=\"font-size:34px; line-height:1;\">&#128230;</div>"
        + "<div style=\"margin-top:12px; font-size:16px; font-weight:600; color:#334155;\">Nenhuma venda registrada hoje</div>"
        + "<div style=\"margin-top:6px; font-size:13px; color:#94a3b8;\">Assim que um pedido entrar, ele aparece neste resumo.</div>"
        + "</td></tr></table>";

    public static string Dashboard(
        int ordersCount,
        string revenue,
        IReadOnlyList<(string Label, int Count)> statusCounts,
        IReadOnlyList<(string Name, int Qty)> products)
    {
        var sb = new StringBuilder();

        // Cards de destaque + status, 2 por linha.
        var cards = new List<string>
        {
            Card("Pedidos", ordersCount.ToString(), "#2563eb"),
            Card("Faturamento", WebUtility.HtmlEncode(revenue), "#16a34a"),
        };
        cards.AddRange(statusCounts.Select(s => Card(s.Label, s.Count.ToString(), "#0f172a")));

        sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 18px;\">");
        for (var i = 0; i < cards.Count; i += 2)
        {
            sb.Append("<tr>").Append(cards[i]);
            sb.Append(i + 1 < cards.Count ? cards[i + 1] : "<td width=\"50%\" style=\"padding:6px;\"></td>");
            sb.Append("</tr>");
        }
        sb.Append("</table>");

        // Tabela de produtos vendidos.
        if (products.Count > 0)
        {
            const string Th = "padding:10px 12px; background:#f8fafc; font-size:11px; text-transform:uppercase; "
                + "letter-spacing:.04em; color:#64748b; border-bottom:1px solid #e8edf3;";
            const string Td = "padding:10px 12px; border-bottom:1px solid #eef2f7; font-size:14px; color:#0f172a;";

            sb.Append("<div style=\"font-size:13px; font-weight:600; color:#334155; margin:0 0 8px;\">Produtos vendidos</div>");
            sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
                + "style=\"border:1px solid #e8edf3; border-radius:10px; overflow:hidden;\">");
            sb.Append($"<tr><th align=\"left\" style=\"{Th}\">Produto</th><th align=\"right\" style=\"{Th}\">Qtd.</th></tr>");
            foreach (var p in products)
            {
                sb.Append("<tr>")
                  .Append($"<td style=\"{Td}\">{WebUtility.HtmlEncode(p.Name)}</td>")
                  .Append($"<td style=\"{Td} text-align:right; font-weight:600;\">{p.Qty}</td>")
                  .Append("</tr>");
            }
            sb.Append("</table>");
        }

        return sb.ToString();
    }

    private static string Card(string label, string value, string accent) =>
        $"<td class=\"sm-stack\" width=\"50%\" valign=\"top\" style=\"{CardTd}\">"
        + "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr><td "
        + $"style=\"{CardBox}\"><div style=\"{CardLabel}\">{WebUtility.HtmlEncode(label)}</div>"
        + $"<div style=\"font-size:22px; font-weight:700; color:{accent}; margin-top:4px;\">{value}</div>"
        + "</td></tr></table></td>";
}
