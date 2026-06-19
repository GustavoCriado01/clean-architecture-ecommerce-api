using System.Text;
using ClosedXML.Excel;
using Store.Application.Exports;
using Store.Infrastructure.Exports;

namespace Store.UnitTests.Infrastructure.Exports;

public class ExportWritersTests
{
    private static readonly DateTime Sample = new(2026, 6, 18, 14, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Csv_EscapesDelimiterQuotesAndNewlines_AndFormatsPtBr()
    {
        var writer = new CsvExportWriter();
        var headers = new[] { "Nome", "Valor", "Data", "Flag" };
        var rows = new List<object?[]>
        {
            new object?[] { "Acme; Ltda", 1234.5m, Sample, true },
            new object?[] { "Linha\ncom quebra", 0m, null, false },
            new object?[] { "Aspas \"x\"", 9.9m, Sample, true },
        };

        var bytes = writer.Write(headers, rows, new CsvWriteOptions(";", IncludeUtf8Bom: true));

        // BOM presente.
        bytes[0].Should().Be(0xEF);
        bytes[1].Should().Be(0xBB);
        bytes[2].Should().Be(0xBF);

        var text = Encoding.UTF8.GetString(bytes);
        text.Should().Contain("\"Acme; Ltda\"");        // delimitador → aspas
        text.Should().Contain("\"Linha\ncom quebra\""); // quebra → aspas
        text.Should().Contain("\"Aspas \"\"x\"\"\"");    // aspas duplicadas
        text.Should().Contain("1.234,50");               // decimal pt-BR
        text.Should().Contain("18/06/2026 14:30");       // data pt-BR
        text.Should().Contain("Sim");
        text.Should().Contain("Não");
    }

    [Fact]
    public void Xlsx_ProducesValidWorkbook_WithHeadersAndTypedCells()
    {
        var writer = new ClosedXmlExportWriter();
        var headers = new[] { "Nome", "Preço", "Criado" };
        var rows = new List<object?[]>
        {
            new object?[] { "Produto A", 19.90m, Sample },
        };

        var bytes = writer.Write("Produtos", headers, rows);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet(1);
        ws.Name.Should().Be("Produtos");
        ws.Cell(1, 1).GetString().Should().Be("Nome");
        ws.Cell(1, 2).GetString().Should().Be("Preço");
        ws.Cell(2, 1).GetString().Should().Be("Produto A");
        ws.Cell(2, 2).GetDouble().Should().Be(19.90);
    }
}
