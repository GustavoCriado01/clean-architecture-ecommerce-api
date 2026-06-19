using Store.Application.Common;
using Store.Domain.Inventory;

namespace Store.Application.Abstractions.Persistence;

public interface IInventoryMovementRepository
{
    void Add(InventoryMovement movement);

    Task<PagedResult<InventoryMovement>> SearchAsync(
        MovementFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
}
