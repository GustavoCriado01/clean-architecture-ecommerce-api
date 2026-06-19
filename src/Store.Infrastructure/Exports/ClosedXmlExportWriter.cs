using ClosedXML.Excel;
using Store.Application.Exports;

namespace Store.Infrastructure.Exports;

/// <summary>
/// Escritor de XLSX via ClosedXML (ADR-047). Uma aba, cabeçalho em negrito, auto-filter,
/// 1ª linha congelada e largura automática. Valores tipados viram célula com o tipo certo
/// (datas/números), mantendo o arquivo útil para análise.
/// </summary>
internal sealed class ClosedXmlExportWriter : IExcelExportWriter
{
    public byte[] Write(string sheetName, string[] headers, IEnumerable<object?[]> rows)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(Sanitize(sheetName));

        for (var c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
        }

        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Length; c++)
                SetCell(ws.Cell(r, c + 1), row[c]);
            r++;
        }

        var lastCol = Math.Max(1, headers.Length);
        ws.Range(1, 1, Math.Max(1, r - 1), lastCol).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void SetCell(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case DateTime dt:
                cell.Value = dt;
                cell.Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                break;
            case DateTimeOffset dto:
                cell.Value = dto.DateTime;
                cell.Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
                break;
            case decimal d:
                cell.Value = d;
                break;
            case int i:
                cell.Value = i;
                break;
            case bool b:
                cell.Value = b ? "Sim" : "Não";
                break;
            case Guid g:
                cell.Value = g.ToString();
                break;
            default:
                cell.Value = value.ToString();
                break;
        }
    }

    /// <summary>Nome de aba do Excel: ≤31 chars e sem caracteres proibidos.</summary>
    private static string Sanitize(string name)
    {
        var clean = new string(name.Where(ch => !"[]*?/\\:".Contains(ch)).ToArray());
        return clean.Length > 31 ? clean[..31] : clean;
    }
}
