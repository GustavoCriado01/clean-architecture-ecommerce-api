namespace Store.Infrastructure.Observability;

/// <summary>
/// Configuração do sink de arquivo de log estruturado (ADR-049), seção <c>LoggingFiles</c>.
/// JSONL com rotação diária + retenção + teto de tamanho. Caminho e ativação configuráveis
/// por ambiente. Em produção, aponte <see cref="Path"/> para um volume persistente.
/// </summary>
public sealed class LoggingFilesOptions
{
    public const string SectionName = "LoggingFiles";

    public bool Enabled { get; set; } = true;

    /// <summary>Caminho base; a data é injetada pelo Serilog (ex.: <c>backend-20260620.jsonl</c>).</summary>
    public string Path { get; set; } = "logs/backend-.jsonl";

    public string RollingInterval { get; set; } = "Day";

    public int RetainedFileCountLimit { get; set; } = 14;

    /// <summary>Teto por arquivo (default 100 MB); ao atingir, rola para um novo arquivo.</summary>
    public long FileSizeLimitBytes { get; set; } = 104_857_600;

    public string MinimumLevel { get; set; } = "Information";
}
