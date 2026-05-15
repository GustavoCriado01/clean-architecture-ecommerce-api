using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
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
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateProductCommand command,
        [FromServices] ICommandHandler<CreateProductCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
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
            request.Price,
            request.Currency,
            request.PromotionalPrice,
            request.CategoryId);
        await handler.HandleAsync(command, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/activate")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<ActivateProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ActivateProductCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<DeactivateProductCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeactivateProductCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/stock")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> UpdateStock(
        Guid id,
        [FromBody] UpdateStockRequest request,
        [FromServices] ICommandHandler<UpdateStockCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UpdateStockCommand(id, request.Quantity, request.Adjustment), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/images")]
    [Authorize(Policy = "AdminOnly")]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<object>> UploadImage(
        Guid id,
        IFormFile file,
        [FromServices] ICommandHandler<UploadProductImageCommand, Uri> handler,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Arquivo é obrigatório." });

        await using var stream = file.OpenReadStream();
        var command = new UploadProductImageCommand(id, stream, file.FileName, file.ContentType);
        var uri = await handler.HandleAsync(command, cancellationToken);
        return Created(uri, new { uri });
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
    public async Task<ActionResult<PagedResult<ProductSummaryDto>>> List(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<ListProductsQuery, PagedResult<ProductSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new ListProductsQuery(page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result);
    }

    [HttpGet("search")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<ProductSummaryDto>>> Search(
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
        return Ok(result);
    }
}

public sealed record UpdateProductRequest(
    string Name,
    string Description,
    decimal Price,
    string Currency,
    decimal? PromotionalPrice,
    Guid CategoryId);

public sealed record UpdateStockRequest(int Quantity, StockAdjustment Adjustment);
