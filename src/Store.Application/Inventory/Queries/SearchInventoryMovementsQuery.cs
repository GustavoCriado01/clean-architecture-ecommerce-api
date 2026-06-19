using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Inventory.Dtos;
using Store.Domain.Inventory;

namespace Store.Application.Inventory.Queries;

public sealed record SearchInventoryMovementsQuery(
    Guid? ProductId = null,
    string? Sku = null,
    string? Search = null,
    MovementType? MovementType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? OrderNumber = null,
    Guid? PerformedByUserId = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<InventoryMovementDto>>;

internal sealed class SearchInventoryMovementsQueryHandler
    : IQueryHandler<SearchInventoryMovementsQuery, PagedResult<InventoryMovementDto>>
{
    private readonly IInventoryMovementRepository _movements;

    public SearchInventoryMovementsQueryHandler(IInventoryMovementRepository movements)
    {
        _movements = movements;
    }

    public async Task<PagedResult<InventoryMovementDto>> HandleAsync(
        SearchInventoryMovementsQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new MovementFilters(
            query.ProductId, query.Sku, query.Search, query.MovementType,
            query.DateFrom, query.DateTo, query.OrderNumber, query.PerformedByUserId);
        var pagination = new PaginationRequest(query.Page, query.PageSize);

        var result = await _movements.SearchAsync(filters, pagination, cancellationToken);
        var items = result.Items.Select(InventoryMovementMapping.ToDto).ToList();
        return new PagedResult<InventoryMovementDto>(items, result.Page, result.PageSize, result.TotalCount);
    }
}

internal static class InventoryMovementMapping
{
    public static InventoryMovementDto ToDto(InventoryMovement m) => new(
        m.Id,
        m.CreatedAt,
        m.ProductId,
        m.ProductNameSnapshot,
        m.ProductSkuSnapshot,
        m.QuantityChange,
        m.MovementType,
        m.Reason,
        m.OrderId,
        m.OrderNumber,
        m.PerformedByUserId,
        m.PerformedByNameSnapshot,
        m.PhysicalBefore,
        m.PhysicalAfter,
        m.ReservedBefore,
        m.ReservedAfter,
        m.AvailableBefore,
        m.AvailableAfter,
        m.Notes);
}
