using Microsoft.Extensions.Logging;

namespace Store.Application.Observability;

/// <summary>
/// Helper para emitir logs de evento estruturados (ADR-049) com nome de evento estável
/// (<see cref="LogEvents"/>) e campos de correlação cruzada (<see cref="LogFields"/>) como
/// PROPRIEDADES — não concatenados no texto. Cada campo vira uma chave pesquisável no JSONL.
/// Valores nulos são descartados. Nunca passe dados sensíveis aqui (use IDs/refs).
/// </summary>
public static class LoggerEventExtensions
{
    public static void LogEvent(
        this ILogger logger,
        string eventName,
        string message,
        IReadOnlyDictionary<string, object?>? fields = null,
        LogLevel level = LogLevel.Information,
        Exception? exception = null)
    {
        if (!logger.IsEnabled(level)) return;

        var scope = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [LogFields.EventName] = eventName,
        };
        if (fields is not null)
        {
            foreach (var (key, value) in fields)
                if (value is not null) scope[key] = value;
        }

        using (logger.BeginScope(scope))
        {
            // Mensagem inclui {EventName} para também aparecer no template de console legível.
            if (exception is null)
                logger.Log(level, "{EventName} {Message}", eventName, message);
            else
                logger.Log(level, exception, "{EventName} {Message}", eventName, message);
        }
    }

    /// <summary>Atalho para um único campo (caso comum).</summary>
    public static void LogEvent(
        this ILogger logger,
        string eventName,
        string message,
        string field,
        object? value,
        LogLevel level = LogLevel.Information)
        => logger.LogEvent(eventName, message, new Dictionary<string, object?> { [field] = value }, level);
}
