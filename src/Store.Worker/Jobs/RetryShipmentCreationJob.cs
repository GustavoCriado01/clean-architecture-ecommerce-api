using Hangfire;
using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>Reprocessa fretes com criação pendente/falha (ADR-035).</summary>
public sealed class RetryShipmentCreationJob
{
    private const int BatchSize = 100;

    private readonly IResilienceMaintenanceService _service;

    public RetryShipmentCreationJob(IResilienceMaintenanceService service)
    {
        _service = service;
    }

    // ADR-040: impede duas execuções concorrentes do mesmo job (não duplica efeito).
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.RetryShipmentCreationsAsync(BatchSize, cancellationToken);
}
