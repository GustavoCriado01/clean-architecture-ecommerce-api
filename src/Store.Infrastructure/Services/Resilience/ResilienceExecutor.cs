using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Registry;
using Polly.Timeout;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Operations;
using Store.Domain.Operations;

namespace Store.Infrastructure.Services.Resilience;

/// <summary>
/// Implementação de <see cref="IResilienceExecutor"/> sobre pipelines Polly v8
/// nomeadas (ADR-039). Executa a ação sob a pipeline e emite log estruturado do
/// desfecho (provider/operação/duração/resultado/timeout/circuito). Nunca loga
/// payload/segredos — só metadados da execução. Em falha, re-lança para o chamador
/// decidir fallback/issue/reconciliação.
/// </summary>
internal sealed class ResilienceExecutor : IResilienceExecutor
{
    private readonly ResiliencePipelineProvider<string> _pipelines;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ResilienceExecutor> _logger;

    public ResilienceExecutor(
        ResiliencePipelineProvider<string> pipelines,
        IServiceScopeFactory scopeFactory,
        ILogger<ResilienceExecutor> logger)
    {
        _pipelines = pipelines;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<T> ExecuteAsync<T>(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        var pipeline = _pipelines.GetPipeline(pipelineName);
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await pipeline.ExecuteAsync(async token => await action(token), cancellationToken);
            sw.Stop();
            _logger.LogInformation(
                "ExternalIntegration provider={Provider} operation={Operation} durationMs={DurationMs} outcome=success",
                pipelineName, operation, sw.ElapsedMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            var timedOut = ex is TimeoutRejectedException;
            var circuitOpen = ex is BrokenCircuitException;
            _logger.LogWarning(
                ex,
                "ExternalIntegration provider={Provider} operation={Operation} durationMs={DurationMs} outcome=failed timedOut={TimedOut} circuitOpen={CircuitOpen}",
                pipelineName, operation, sw.ElapsedMilliseconds, timedOut, circuitOpen);

            // ADR-041: circuito ABERTO é evento de alto sinal e baixa frequência →
            // gera alerta operacional (best-effort, escopo próprio, nunca quebra o fluxo).
            if (circuitOpen)
                await RaiseCircuitOpenAlertAsync(pipelineName, operation, ex.Message);

            throw;
        }
    }

    private async Task RaiseCircuitOpenAlertAsync(string provider, string operation, string error)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var alerts = scope.ServiceProvider.GetRequiredService<IOperationalAlertService>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await alerts.RaiseAsync(new OperationalAlertRequest(
                OperationalAlertType.IntegrationCircuitOpen,
                OperationalAlertSeverity.Warning,
                OperationalAlertKeys.IntegrationCircuitOpen(provider),
                $"Integração indisponível: {provider}",
                $"O circuit breaker do provider '{provider}' está aberto (operação '{operation}').",
                "Integration", ProviderName: provider, LastError: error,
                EscalateTo: OperationalAlertSeverity.Critical), CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception alertEx)
        {
            _logger.LogWarning(alertEx, "Falha ao registrar alerta de circuito aberto para {Provider}.", provider);
        }
    }

    public Task ExecuteAsync(
        string pipelineName,
        string operation,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken) =>
        ExecuteAsync(pipelineName, operation, async token =>
        {
            await action(token);
            return true;
        }, cancellationToken);
}
