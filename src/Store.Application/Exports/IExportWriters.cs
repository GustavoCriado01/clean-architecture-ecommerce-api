namespace Store.Application.Exports;

/// <summary>Opções do CSV (ADR-047): delimitador + BOM (Excel pt-BR).</summary>
public sealed record CsvWriteOptions(string Delimiter, bool IncludeUtf8Bom);

/// <summary>
/// Escreve CSV. Valores tipados (string/decimal/DateTime/bool) são formatados pt-BR e
/// escapados (RFC-4180). <paramref name="rows"/> é enumerado uma vez (streaming-friendly).
/// </summary>
public interface ICsvExportWriter
{
    byte[] Write(string[] headers, IEnumerable<object?[]> rows, CsvWriteOptions options);
}

/// <summary>
/// Escreve XLSX (uma aba). Valores tipados viram célula com o tipo correto (datas/números).
/// Cabeçalho em negrito + auto-filter + congelar 1ª linha + largura automática simples.
/// </summary>
public interface IExcelExportWriter
{
    byte[] Write(string sheetName, string[] headers, IEnumerable<object?[]> rows);
}
