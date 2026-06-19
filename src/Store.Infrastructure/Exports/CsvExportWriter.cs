using System.Globalization;
using System.Text;
using Store.Application.Exports;

namespace Store.Infrastructure.Exports;

/// <summary>
/// Escritor de CSV próprio (ADR-047) — sem dependência externa. UTF-8 (+ BOM opcional
/// para o Excel abrir acentos), delimitador configurável, escape RFC-4180. Valores
/// tipados são formatados em pt-BR (datas/decimais).
/// </summary>
internal sealed class CsvExportWriter : ICsvExportWriter
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public byte[] Write(string[] headers, IEnumerable<object?[]> rows, CsvWriteOptions options)
    {
        var delimiter = string.IsNullOrEmpty(options.Delimiter) ? ";" : options.Delimiter;
        var sb = new StringBuilder();

        sb.AppendLine(string.Join(delimiter, headers.Select(h => Escape(h, delimiter))));
        foreach (var row in rows)
            sb.AppendLine(string.Join(delimiter, row.Select(cell => Escape(Format(cell), delimiter))));

        var text = sb.ToString();
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var body = encoding.GetBytes(text);
        if (!options.IncludeUtf8Bom) return body;

        // GetBytes não emite o preâmbulo; prependa o BOM manualmente (Excel pt-BR).
        var bom = Encoding.UTF8.GetPreamble();
        var result = new byte[bom.Length + body.Length];
        Buffer.BlockCopy(bom, 0, result, 0, bom.Length);
        Buffer.BlockCopy(body, 0, result, bom.Length, body.Length);
        return result;
    }

    private static string Format(object? cell) => cell switch
    {
        null => string.Empty,
        DateTime dt => dt.ToString("dd/MM/yyyy HH:mm", PtBr),
        DateTimeOffset dto => dto.ToString("dd/MM/yyyy HH:mm", PtBr),
        decimal d => d.ToString("N2", PtBr),
        double d => d.ToString("N2", PtBr),
        bool b => b ? "Sim" : "Não",
        IFormattable f => f.ToString(null, PtBr),
        _ => cell.ToString() ?? string.Empty,
    };

    private static string Escape(string value, string delimiter)
    {
        var needsQuote = value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            || value.Contains(delimiter);
        if (!needsQuote) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
