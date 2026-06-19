using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Store.Infrastructure.Observability;

/// <summary>
/// Configuração compartilhada de logging estruturado (ADR-049) para API e Worker:
/// sink de arquivo JSONL (<see cref="CompactJsonFormatter"/>) com rotação/retenção/teto,
/// enriquecimento e a política de sanitização. Mantém o Console (legível em Dev) e o
/// <c>ReadFrom.Configuration</c> intactos — só adiciona o arquivo + a rede de segurança.
/// </summary>
public static class SerilogConfigurationExtensions
{
    /// <summary>
    /// Adiciona o sink de arquivo JSONL conforme a seção <c>LoggingFiles</c>. Se a opção
    /// não definir um <c>Path</c>, usa <paramref name="defaultPath"/> (ex.: <c>logs/backend-.jsonl</c>).
    /// </summary>
    public static LoggerConfiguration AddStructuredFileLogging(
        this LoggerConfiguration loggerConfiguration,
        IConfiguration configuration,
        string defaultPath)
    {
        // Rede de segurança contra vazamento + enriquecimento padrão.
        loggerConfiguration
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", defaultPath.Contains("worker", StringComparison.OrdinalIgnoreCase) ? "Worker" : "Backend")
            .Destructure.With(new SensitiveDataDestructuringPolicy());

        var options = configuration.GetSection(LoggingFilesOptions.SectionName).Get<LoggingFilesOptions>()
            ?? new LoggingFilesOptions { Path = defaultPath };

        if (!options.Enabled) return loggerConfiguration;

        var path = string.IsNullOrWhiteSpace(options.Path) ? defaultPath : options.Path;
        var rolling = Enum.TryParse<RollingInterval>(options.RollingInterval, ignoreCase: true, out var ri)
            ? ri : RollingInterval.Day;
        var minLevel = Enum.TryParse<LogEventLevel>(options.MinimumLevel, ignoreCase: true, out var lvl)
            ? lvl : LogEventLevel.Information;

        loggerConfiguration.WriteTo.File(
            formatter: new CompactJsonFormatter(),
            path: path,
            restrictedToMinimumLevel: minLevel,
            rollingInterval: rolling,
            retainedFileCountLimit: options.RetainedFileCountLimit,
            fileSizeLimitBytes: options.FileSizeLimitBytes,
            rollOnFileSizeLimit: true,
            shared: true);

        return loggerConfiguration;
    }
}
