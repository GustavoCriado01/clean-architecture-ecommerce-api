using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Inventory.Dtos;
using Store.Domain.Inventory;

namespace Store.Application.Inventory.Queries;

/// <summary>Histórico de estoque de um produto específico (aba no detalhe).</summary>
public sealed record GetProductInventoryMovementsQuery(
    Guid ProductId,
    MovementType? MovementType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<InventoryMovementDto>>;

internal sealed class GetProductInventoryMovementsQueryHandler
    : IQueryHandler<GetProductInventoryMovementsQuery, PagedResult<InventoryMovementDto>>
{
    private readonly IInventoryMovementRepository _movements;

    public GetProductInventoryMovementsQueryHandler(IInventoryMovementRepository movements)
    {
        _movements = movements;
    }

    public async Task<PagedResult<InventoryMovementDto>> HandleAsync(
        GetProductInventoryMovementsQuery query,
        CancellationToken cancellationToken)
    {
        var filters = new MovementFilters(
            ProductId: query.ProductId,
            MovementType: query.MovementType,
            DateFrom: query.DateFrom,
            DateTo: query.DateTo);
        var pagination = new PaginationRequest(query.Page, query.PageSize);

        var result = await _movements.SearchAsync(filters, pagination, cancellationToken);
        var items = result.Items.Select(InventoryMovementMapping.ToDto).ToList();
        return new PagedResult<InventoryMovementDto>(items, result.Page, result.PageSize, result.TotalCount);
    }
}
