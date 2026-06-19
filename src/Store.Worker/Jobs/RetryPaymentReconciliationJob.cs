using Hangfire;
using Store.Application.Operations;

namespace Store.Worker.Jobs;

/// <summary>
/// Reconcilia cobranças incertas (ADR-039): consulta o provider e aprova/recusa o
/// pagamento pendente conforme o desfecho — nunca recobra.
/// </summary>
public sealed class RetryPaymentReconciliationJob
{
    private const int BatchSize = 100;

    private readonly IResilienceMaintenanceService _service;

    public RetryPaymentReconciliationJob(IResilienceMaintenanceService service)
    {
        _service = service;
    }

    // ADR-040: sem execuções concorrentes — evita reconciliar/aprovar em duplicidade.
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.ReconcilePendingPaymentsAsync(BatchSize, cancellationToken);
}
