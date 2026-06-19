using Store.Application.Inventory;

namespace Store.Worker.Jobs;

/// <summary>
/// Job recorrente (a cada 1 min) que expira reservas de estoque vencidas,
/// devolvendo a disponibilidade. Não envia e-mails nesta versão.
/// </summary>
public sealed class InventoryReservationCleanupJob
{
    private const int BatchSize = 200;

    private readonly IInventoryReservationService _service;

    public InventoryReservationCleanupJob(IInventoryReservationService service)
    {
        _service = service;
    }

    public Task RunAsync(CancellationToken cancellationToken) =>
        _service.ExpireReservationsAsync(BatchSize, cancellationToken);
}
