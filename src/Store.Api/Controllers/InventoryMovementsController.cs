using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Inventory.Dtos;
using Store.Application.Inventory.Queries;
using Store.Domain.Inventory;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/inventory-movements")]
[RequirePermission(Permission.ViewInventory)]
public sealed class InventoryMovementsController : ControllerBase
{
    /// <summary>Livro-razão global de movimentações de estoque (somente leitura).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<InventoryMovementDto>>> Search(
        [FromQuery] Guid? productId,
        [FromQuery] string? sku,
        [FromQuery] string? search,
        [FromQuery] MovementType? movementType,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] string? orderNumber,
        [FromQuery] Guid? performedByUserId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchInventoryMovementsQuery, PagedResult<InventoryMovementDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchInventoryMovementsQuery(
            productId, sku, search, movementType, dateFrom, dateTo, orderNumber, performedByUserId,
            page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }
}
