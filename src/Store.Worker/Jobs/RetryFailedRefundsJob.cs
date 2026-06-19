using Hangfire;
using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>Re-tenta estornos pendentes/falhos de issues abertas (ADR-034).</summary>
public sealed class RetryFailedRefundsJob
{
    private const int BatchSize = 100;

    private readonly IResilienceMaintenanceService _service;

    public RetryFailedRefundsJob(IResilienceMaintenanceService service)
    {
        _service = service;
    }

    // ADR-040: sem execuções concorrentes — não dispara dois estornos do mesmo pagamento.
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.RetryFailedRefundsAsync(BatchSize, cancellationToken);
}
