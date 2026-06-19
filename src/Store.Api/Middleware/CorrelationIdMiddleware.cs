using System.Diagnostics;
using System.Text.RegularExpressions;
using Serilog.Context;
using Store.Application.Abstractions.Observability;
using Store.Application.Observability;

namespace Store.Api.Middleware;

/// <summary>
/// CorrelationId end-to-end (ADR-049): reutiliza um <c>X-Correlation-Id</c> válido recebido
/// ou gera um novo; devolve no header da resposta; publica em <see cref="ICorrelationContext"/>
/// (AsyncLocal, para handlers/serviços), em <c>HttpContext.Items</c> (para o ProblemDetails)
/// e no <c>LogContext</c> do Serilog (CorrelationId + RequestId + TraceId).
/// </summary>
public sealed partial class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemsKey = "CorrelationId";

    private readonly RequestDelegate _next;
    private readonly ICorrelationContext _correlation;

    public CorrelationIdMiddleware(RequestDelegate next, ICorrelationContext correlation)
    {
        _next = next;
        _correlation = correlation;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);
        context.Items[ItemsKey] = correlationId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        var requestId = context.TraceIdentifier;
        var traceId = Activity.Current?.Id;

        using (_correlation.BeginScope(correlationId))
        using (LogContext.PushProperty(LogFields.CorrelationId, correlationId))
        using (LogContext.PushProperty(LogFields.RequestId, requestId))
        using (LogContext.PushProperty(LogFields.TraceId, traceId))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var incoming))
        {
            var candidate = incoming.ToString();
            if (IsValid(candidate)) return candidate.Trim();
        }
        return Guid.NewGuid().ToString("N");
    }

    // Aceita só ids "sãos" (evita log injection / valores gigantes): alfanumérico,
    // hífen, dois-pontos e ponto, até 128 chars.
    private static bool IsValid(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && SafeIdRegex().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9._:-]+$")]
    private static partial Regex SafeIdRegex();
}
