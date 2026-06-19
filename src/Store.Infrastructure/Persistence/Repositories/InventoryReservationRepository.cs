using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Inventory;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class InventoryReservationRepository : IInventoryReservationRepository
{
    private readonly StoreDbContext _db;

    public InventoryReservationRepository(StoreDbContext db)
    {
        _db = db;
    }

    public async Task<int> GetActiveReservedQuantityAsync(Guid productId, CancellationToken cancellationToken)
    {
        return await _db.InventoryReservations
            .Where(r => r.ProductId == productId && r.Status == ReservationStatus.Active)
            .SumAsync(r => (int?)r.Quantity, cancellationToken) ?? 0;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetActiveReservedQuantitiesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
            return new Dictionary<Guid, int>();

        var rows = await _db.InventoryReservations
            .AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Active && productIds.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Reserved = g.Sum(x => x.Quantity) })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.ProductId, x => x.Reserved);
    }

    public async Task<IReadOnlyList<InventoryReservation>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        return await _db.InventoryReservations
            .Where(r => r.OrderId == orderId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InventoryReservation>> GetExpiredActiveAsync(
        DateTime now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        return await _db.InventoryReservations
            .Where(r => r.Status == ReservationStatus.Active && r.ExpiresAt < now)
            .OrderBy(r => r.ExpiresAt)
            .Take(batchSize <= 0 ? 100 : batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task LockProductsForUpdateAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0) return;

        // Lock pessimista: serializa criação concorrente de reservas do mesmo
        // produto. Postgres bloqueia as linhas até o commit da transação atual.
        var ids = productIds.Distinct().ToArray();
        await _db.Database.ExecuteSqlRawAsync(
            "SELECT 1 FROM \"Products\" WHERE \"Id\" = ANY({0}) FOR UPDATE",
            new object[] { ids },
            cancellationToken);
    }

    public void Add(InventoryReservation reservation) => _db.InventoryReservations.Add(reservation);

    public void Update(InventoryReservation reservation) => _db.InventoryReservations.Update(reservation);
}
