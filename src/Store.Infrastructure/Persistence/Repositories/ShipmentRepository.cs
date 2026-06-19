using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class ShipmentRepository : IShipmentRepository
{
    private readonly StoreDbContext _db;

    public ShipmentRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Shipment?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Shipments.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<Shipment?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken) =>
        _db.Shipments.FirstOrDefaultAsync(s => s.OrderId == orderId, cancellationToken);

    public async Task<IReadOnlyList<Shipment>> GetByStatusesAsync(
        IReadOnlyCollection<ShipmentStatus> statuses, int batchSize, CancellationToken cancellationToken) =>
        await _db.Shipments
            .Where(s => statuses.Contains(s.Status))
            .OrderBy(s => s.UpdatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public void Add(Shipment shipment) => _db.Shipments.Add(shipment);

    public void Update(Shipment shipment) => _db.Shipments.Update(shipment);
}
