using Hangfire.Common;
using Hangfire.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Operations;
using Store.Domain.Operations;

namespace Store.Worker.Hangfire;

/// <summary>
/// Filtro de servidor do Hangfire (ADR-041) que, quando um job falha, registra um
/// alerta operacional <c>JobRepeatedFailure</c>. A deduplicação por job + contagem
/// de ocorrências faz o alerta escalar para Critical em falhas repetidas — sem
/// depender do dashboard do Hangfire nem de tabela própria de execução.
/// </summary>
public sealed class JobFailureAlertFilter : IServerFilter
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobFailureAlertFilter> _logger;

    public JobFailureAlertFilter(IServiceScopeFactory scopeFactory, ILogger<JobFailureAlertFilter> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public void OnPerforming(PerformingContext context) { }

    public void OnPerformed(PerformedContext context)
    {
        if (context.Exception is null || context.Canceled) return;

        var jobName = context.BackgroundJob.Job?.Type?.Name ?? "UnknownJob";
        var error = context.Exception.GetBaseException().Message;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alerts = scope.ServiceProvider.GetRequiredService<IOperationalAlertService>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            alerts.RaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.JobRepeatedFailure,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.JobRepeatedFailure(jobName),
                $"Job falhando: {jobName}",
                $"O job '{jobName}' falhou ao menos uma vez. Ocorrências repetidas elevam a severidade.",
                "Job", JobName: jobName, LastError: error,
                EscalateTo: OperationalAlertSeverity.Critical), CancellationToken.None)
                .GetAwaiter().GetResult();
            uow.SaveChangesAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            // Best-effort: nunca interferir no resultado do job por causa do alerta.
            _logger.LogWarning(ex, "Falha ao registrar alerta de falha do job {JobName}.", jobName);
        }
    }
}
