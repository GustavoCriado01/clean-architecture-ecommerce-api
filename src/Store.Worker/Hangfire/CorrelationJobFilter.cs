using System.Diagnostics;
using Hangfire.Common;
using Hangfire.Server;
using Microsoft.Extensions.Logging;
using Serilog.Context;
using Store.Application.Abstractions.Observability;
using Store.Application.Observability;

namespace Store.Worker.Hangfire;

/// <summary>
/// Filtro de servidor do Hangfire (ADR-049) que dá observabilidade uniforme a TODO job:
/// gera um <c>correlationId</c> por execução, publica em <see cref="ICorrelationContext"/>
/// (AsyncLocal — flui para o job e seus serviços) e no <c>LogContext</c> (CorrelationId +
/// JobName + JobRunId), e loga <c>job.started</c>/<c>job.completed</c>/<c>job.failed</c> com
/// <c>durationMs</c>. Registrado como filtro global; não interfere no resultado do job.
/// </summary>
public sealed class CorrelationJobFilter : IServerFilter
{
    private const string ItemsKey = "Observability.Scopes";
    private const string StopwatchKey = "Observability.Stopwatch";

    private readonly ICorrelationContext _correlation;
    private readonly ILogger<CorrelationJobFilter> _logger;

    public CorrelationJobFilter(ICorrelationContext correlation, ILogger<CorrelationJobFilter> logger)
    {
        _correlation = correlation;
        _logger = logger;
    }

    public void OnPerforming(PerformingContext context)
    {
        var type = context.BackgroundJob.Job?.Type?.Name ?? "UnknownJob";
        var method = context.BackgroundJob.Job?.Method?.Name ?? "Run";
        var jobName = $"{type}.{method}";
        var jobRunId = context.BackgroundJob.Id;
        var correlationId = $"job-{Guid.NewGuid():N}";

        var scopes = new List<IDisposable>
        {
            _correlation.BeginScope(correlationId),
            LogContext.PushProperty(LogFields.CorrelationId, correlationId),
            LogContext.PushProperty(LogFields.JobName, jobName),
            LogContext.PushProperty(LogFields.JobRunId, jobRunId),
        };
        context.Items[ItemsKey] = scopes;
        context.Items[StopwatchKey] = Stopwatch.StartNew();

        _logger.LogEvent(LogEvents.JobStarted, $"Job iniciado: {jobName}.");
    }

    public void OnPerformed(PerformedContext context)
    {
        var elapsedMs = context.Items.TryGetValue(StopwatchKey, out var sw) && sw is Stopwatch stopwatch
            ? stopwatch.ElapsedMilliseconds : (long?)null;
        var jobName = $"{context.BackgroundJob.Job?.Type?.Name}.{context.BackgroundJob.Job?.Method?.Name}";

        var fields = new Dictionary<string, object?> { [LogFields.DurationMs] = elapsedMs };
        if (context.Exception is not null && !context.Canceled)
        {
            fields[LogFields.Status] = "failed";
            fields[LogFields.ExceptionType] = context.Exception.GetBaseException().GetType().Name;
            _logger.LogEvent(LogEvents.JobFailed, $"Job falhou: {jobName}.", fields, LogLevel.Error);
        }
        else
        {
            fields[LogFields.Status] = context.Canceled ? "canceled" : "completed";
            _logger.LogEvent(LogEvents.JobCompleted, $"Job concluído: {jobName}.", fields);
        }

        if (context.Items.TryGetValue(ItemsKey, out var s) && s is List<IDisposable> list)
            for (var i = list.Count - 1; i >= 0; i--) list[i].Dispose();
    }
}
