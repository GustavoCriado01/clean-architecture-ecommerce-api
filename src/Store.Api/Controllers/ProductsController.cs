using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Products.Commands;
using Store.Application.Products.Dtos;
using Store.Application.Products.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    [HttpPost]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateProductCommand command,
        [FromServices] ICommandHandler<CreateProductCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateProductRequest request,
        [FromServices] ICommandHandler<UpdateProductCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateProductCommand(
            id,
            request.Name,
            request.Description,
            request.Sku,
            request.Price,
            request.Currency,
            request.PromotionalPrice,
            request.CategoryId);
        await handler.HandleAsync(command, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/activate")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<ActivateProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ActivateProductCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<DeactivateProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeactivateProductCommand(id), cancellationToken);
        return NoContent();
    }

    // Delete lógico (ADR-038): remove da Store/operação, preserva histórico.
    // Apenas Administrador (DeleteProducts é herdada só pelo Administrator).
    [HttpDelete("{id:guid}")]
    [RequirePermission(Permission.DeleteProducts)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] string? reason,
        [FromServices] ICommandHandler<DeleteProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteProductCommand(id, reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [RequirePermission(Permission.DeleteProducts)]
    public async Task<IActionResult> Restore(
        Guid id,
        [FromServices] ICommandHandler<RestoreProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RestoreProductCommand(id), cancellationToken);
        return NoContent();
    }

    // Listagem administrativa com filtro de delete lógico (ADR-038). Diferente da
    // busca pública /search, permite ver inativos/removidos. Autenticada.
    [HttpGet("admin")]
    [RequirePermission(Permission.ViewProducts)]
    public async Task<ActionResult<PagedResponse<ProductSummaryDto>>> SearchForAdmin(
        [FromQuery] string? term,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? status,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchProductsForAdminQuery, PagedResult<ProductSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var (isActive, scope) = AdminListStatusFilter.Parse(status);
        var query = new SearchProductsForAdminQuery(
            term,
            categoryId,
            isActive,
            scope,
            page > 0 ? page : 1,
            pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpPatch("{id:guid}/stock")]
    [RequirePermission(Permission.ManageInventory)]
    public async Task<IActionResult> UpdateStock(
        Guid id,
        [FromBody] UpdateStockRequest request,
        [FromServices] ICommandHandler<UpdateStockCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(
            new UpdateStockCommand(
                id, request.Quantity, request.Adjustment, request.Reason,
                request.ExpectedCurrentStock, request.ConfirmLargeDecrease),
            cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/images")]
    [RequirePermission(Permission.ManageProducts)]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<ProductImageDto>> UploadImage(
        Guid id,
        IFormFile file,
        [FromForm] string? altText,
        [FromServices] ICommandHandler<AddProductImageCommand, ProductImageDto> handler,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Arquivo é obrigatório." });

        await using var stream = file.OpenReadStream();
        var command = new AddProductImageCommand(id, stream, file.FileName, file.ContentType, altText);
        var image = await handler.HandleAsync(command, cancellationToken);
        return Created(image.Url, image);
    }

    [HttpGet("{id:guid}/inventory-movements")]
    [RequirePermission(Permission.ViewInventory)]
    public async Task<ActionResult<PagedResponse<Store.Application.Inventory.Dtos.InventoryMovementDto>>> InventoryMovements(
        Guid id,
        [FromQuery] Store.Domain.Inventory.MovementType? movementType,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<Store.Application.Inventory.Queries.GetProductInventoryMovementsQuery, PagedResult<Store.Application.Inventory.Dtos.InventoryMovementDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new Store.Application.Inventory.Queries.GetProductInventoryMovementsQuery(
            id, movementType, dateFrom, dateTo, page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}/images")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ProductImageDto>>> ListImages(
        Guid id,
        [FromServices] IQueryHandler<ListProductImagesQuery, IReadOnlyList<ProductImageDto>> handler,
        CancellationToken cancellationToken)
    {
        var images = await handler.HandleAsync(new ListProductImagesQuery(id), cancellationToken);
        return Ok(images);
    }

    [HttpPatch("{id:guid}/images/{imageId:guid}/main")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<IActionResult> SetMainImage(
        Guid id,
        Guid imageId,
        [FromServices] ICommandHandler<SetMainProductImageCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SetMainProductImageCommand(id, imageId), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<IActionResult> DeleteImage(
        Guid id,
        Guid imageId,
        [FromServices] ICommandHandler<RemoveProductImageCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RemoveProductImageCommand(id, imageId), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ProductDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetProductByIdQuery, ProductDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetProductByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResponse<ProductSummaryDto>>> List(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListProductsQuery, PagedResult<ProductSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new ListProductsQuery(page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("skus/search")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<ActionResult<IReadOnlyList<string>>> SearchSkus(
        [FromQuery] string? term,
        [FromQuery] int limit,
        [FromServices] IQueryHandler<SearchProductSkusQuery, IReadOnlyList<string>> handler,
        CancellationToken cancellationToken)
    {
        var effectiveLimit = limit > 0 ? Math.Min(limit, 50) : 10;
        var result = await handler.HandleAsync(new SearchProductSkusQuery(term, effectiveLimit), cancellationToken);
        return Ok(result);
    }

    // BUGFIX SPRINT — endpoint paginado para o SkuCombobox no cadastro/edição de
    // produto. Inclui productId, sku, productName e isActive — payload rico para
    // alimentar o dropdown com contexto além do código.
    [HttpGet("skus")]
    [RequirePermission(Permission.ManageProducts)]
    public async Task<ActionResult<PagedResponse<SkuSuggestionDto>>> SearchSkuSuggestions(
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchSkuSuggestionsQuery, PagedResult<SkuSuggestionDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchSkuSuggestionsQuery(
            search,
            page > 0 ? page : 1,
            pageSize > 0 ? pageSize : 10);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("search")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResponse<ProductSummaryDto>>> Search(
        [FromQuery] string? term,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool? isActive,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchProductsQuery, PagedResult<ProductSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchProductsQuery(
            term,
            categoryId,
            isActive,
            page > 0 ? page : 1,
            pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }
}

public sealed record UpdateProductRequest(
    string Name,
    string Description,
    string Sku,
    decimal Price,
    string Currency,
    decimal? PromotionalPrice,
    Guid CategoryId);

public sealed record UpdateStockRequest(
    int Quantity,
    StockAdjustment Adjustment,
    string Reason,
    int? ExpectedCurrentStock = null,
    bool ConfirmLargeDecrease = false);
