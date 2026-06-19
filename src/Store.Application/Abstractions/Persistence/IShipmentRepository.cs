using Store.Domain.Shipping;

namespace Store.Application.Abstractions.Persistence;

public interface IShipmentRepository
{
    Task<Shipment?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Shipment?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Fretes em estados retryable (PendingCreation/CreationFailed/CancelRequested/CancelFailed).</summary>
    Task<IReadOnlyList<Shipment>> GetByStatusesAsync(
        IReadOnlyCollection<ShipmentStatus> statuses, int batchSize, CancellationToken cancellationToken);

    void Add(Shipment shipment);
    void Update(Shipment shipment);
}
