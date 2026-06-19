using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>Detecta pedidos presos em status intermediário e abre issue (ADR-034).</summary>
public sealed class DetectStuckOrdersJob
{
    private const int BatchSize = 200;

    private readonly IResilienceMaintenanceService _service;

    public DetectStuckOrdersJob(IResilienceMaintenanceService service)
    {
        _service = service;
    }

    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.DetectStuckOrdersAsync(BatchSize, cancellationToken);
}
