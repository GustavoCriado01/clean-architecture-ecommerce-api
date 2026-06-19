using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Inventory;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class InventoryMovementRepository : IInventoryMovementRepository
{
    private readonly StoreDbContext _db;

    public InventoryMovementRepository(StoreDbContext db)
    {
        _db = db;
    }

    public void Add(InventoryMovement movement) => _db.InventoryMovements.Add(movement);

    public async Task<PagedResult<InventoryMovement>> SearchAsync(
        MovementFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = _db.InventoryMovements.AsNoTracking().AsQueryable();

        if (filters.ProductId.HasValue)
            query = query.Where(m => m.ProductId == filters.ProductId.Value);

        if (!string.IsNullOrWhiteSpace(filters.Sku))
        {
            var pattern = $"%{filters.Sku.Trim()}%";
            query = query.Where(m => EF.Functions.ILike(m.ProductSkuSnapshot, pattern));
        }

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var pattern = $"%{filters.Search.Trim()}%";
            query = query.Where(m =>
                EF.Functions.ILike(m.ProductNameSnapshot, pattern) ||
                EF.Functions.ILike(m.ProductSkuSnapshot, pattern));
        }

        if (filters.MovementType.HasValue)
            query = query.Where(m => m.MovementType == filters.MovementType.Value);

        if (filters.DateFrom.HasValue)
            query = query.Where(m => m.CreatedAt >= filters.DateFrom.Value);

        if (filters.DateTo.HasValue)
            query = query.Where(m => m.CreatedAt <= filters.DateTo.Value);

        if (!string.IsNullOrWhiteSpace(filters.OrderNumber))
        {
            var pattern = $"%{filters.OrderNumber.Trim()}%";
            query = query.Where(m => m.OrderNumber != null && EF.Functions.ILike(m.OrderNumber, pattern));
        }

        if (filters.PerformedByUserId.HasValue)
            query = query.Where(m => m.PerformedByUserId == filters.PerformedByUserId.Value);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Skip(pagination.Skip)
            .Take(pagination.Take)
            .ToListAsync(cancellationToken);

        return new PagedResult<InventoryMovement>(items, pagination.Page, pagination.Take, total);
    }
}
