namespace Store.Application.Exports;

/// <summary>Formato de exportação (ADR-047). Allowlist — validado na borda.</summary>
public enum ExportFormat
{
    Csv = 1,
    Xlsx = 2,
}

/// <summary>Resultado de uma exportação síncrona: bytes prontos + metadados.</summary>
public sealed record ExportResult(byte[] Content, string FileName, string ContentType, int RowCount);
