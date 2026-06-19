namespace Store.Application.Common;

/// <summary>Configuração da exportação de dados do Admin (ADR-047). Seção <c>AdminExports</c>.</summary>
public sealed class AdminExportOptions
{
    public const string SectionName = "AdminExports";

    public bool Enabled { get; set; } = true;
    public int MaxRowsOrders { get; set; } = 10_000;
    public int MaxRowsCustomers { get; set; } = 10_000;
    public int MaxRowsProducts { get; set; } = 20_000;
    /// <summary>Período máximo (dias) permitido na exportação de pedidos.</summary>
    public int MaxOrderExportPeriodDays { get; set; } = 366;
    public string CsvDelimiter { get; set; } = ";";
    public bool IncludeUtf8Bom { get; set; } = true;
}
