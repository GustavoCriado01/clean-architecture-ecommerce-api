using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>Expira pedidos em AwaitingPayment fora do prazo de pagamento (ADR-034).</summary>
public sealed class ExpireAwaitingPaymentOrdersJob
{
    private const int BatchSize = 200;

    private readonly IResilienceMaintenanceService _service;

    public ExpireAwaitingPaymentOrdersJob(IResilienceMaintenanceService service)
    {
        _service = service;
    }

    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.ExpireAwaitingPaymentOrdersAsync(BatchSize, cancellationToken);
}
