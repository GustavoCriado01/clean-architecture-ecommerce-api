using System.Net;
using System.Text;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Carts.Recovery;

/// <summary>
/// Monta os blocos HTML/texto da lista de itens do carrinho abandonado,
/// injetados no template via placeholders <c>*Html</c>. Espelha
/// <c>OrderEmailHtml</c>: valores dinâmicos são HTML-escapados (anti-XSS); a
/// thumbnail do produto só entra quando há URL https controlada pela loja.
/// </summary>
internal static class CartEmailHtml
{
    private const string Th = "padding:10px 12px; background:#f8fafc; font-size:11px; text-transform:uppercase; "
        + "letter-spacing:.04em; color:#64748b; border-bottom:1px solid #e8edf3;";
    private const string Td = "padding:10px 12px; border-bottom:1px solid #eef2f7; font-size:14px; color:#0f172a;";

    private static string Money(decimal amount) => $"R$ {amount:F2}";

    public static string ItemsTableHtml(IReadOnlyList<EligibleAbandonedCartItem> items)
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
            var name = WebUtility.HtmlEncode(i.ProductName);
            var thumb = SafeImage(i.ImageUrl);
            var productCell = thumb is null
                ? name
                : $"<img src=\"{thumb}\" alt=\"\" width=\"40\" height=\"40\" "
                  + "style=\"vertical-align:middle; border-radius:6px; margin-right:8px; object-fit:cover;\">" + name;
            sb.Append("<tr>")
              .Append($"<td style=\"{Td}\">{productCell}</td>")
              .Append($"<td style=\"{Td} text-align:center;\">{i.Quantity}</td>")
              .Append($"<td style=\"{Td} text-align:right; color:#64748b;\">{Money(i.UnitAmount)}</td>")
              .Append($"<td style=\"{Td} text-align:right; font-weight:600;\">{Money(i.UnitAmount * i.Quantity)}</td>")
              .Append("</tr>");
        }
        sb.Append("</table>");
        return sb.ToString();
    }

    public static string ItemsText(IReadOnlyList<EligibleAbandonedCartItem> items) =>
        string.Join("\n", items.Select(i => $"- {i.ProductName} x{i.Quantity} — {Money(i.UnitAmount * i.Quantity)}"));

    public static decimal Subtotal(IReadOnlyList<EligibleAbandonedCartItem> items) =>
        items.Sum(i => i.UnitAmount * i.Quantity);

    /// <summary>Só aceita imagens http(s); qualquer outro esquema é descartado.</summary>
    private static string? SafeImage(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();
        var ok = trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        return ok ? WebUtility.HtmlEncode(trimmed) : null;
    }
}
