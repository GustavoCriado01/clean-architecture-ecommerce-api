using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Categories.Commands;
using Store.Application.Categories.Dtos;
using Store.Application.Categories.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateCategoryCommand command,
        [FromServices] ICommandHandler<CreateCategoryCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetBySlug), new { slug = command.Slug.Trim().ToLowerInvariant() }, new { id });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateCategoryRequest request,
        [FromServices] ICommandHandler<UpdateCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UpdateCategoryCommand(id, request.Name, request.Slug), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/activate")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<ActivateCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ActivateCategoryCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<DeactivateCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeactivateCategoryCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> List(
        [FromQuery] bool? activeOnly,
        [FromServices] IQueryHandler<ListCategoriesQuery, IReadOnlyList<CategoryDto>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListCategoriesQuery(activeOnly), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<CategoryDto>> GetBySlug(
        string slug,
        [FromServices] IQueryHandler<GetCategoryBySlugQuery, CategoryDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetCategoryBySlugQuery(slug), cancellationToken);
        return Ok(dto);
    }
}

public sealed record UpdateCategoryRequest(string Name, string Slug);
