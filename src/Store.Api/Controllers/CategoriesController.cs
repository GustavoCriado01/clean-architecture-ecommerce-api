using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Categories.Commands;
using Store.Application.Categories.Dtos;
using Store.Application.Categories.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    [HttpPost]
    [RequirePermission(Permission.ManageCategories)]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateCategoryCommand command,
        [FromServices] ICommandHandler<CreateCategoryCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetBySlug), new { slug = command.Slug.Trim().ToLowerInvariant() }, new { id });
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(Permission.ManageCategories)]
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
    [RequirePermission(Permission.ManageCategories)]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<ActivateCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ActivateCategoryCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    [RequirePermission(Permission.ManageCategories)]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<DeactivateCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeactivateCategoryCommand(id), cancellationToken);
        return NoContent();
    }

    // Delete lógico (ADR-038): bloqueia se houver produtos ativos associados.
    // Apenas Administrador (DeleteCategories herdada só pelo Administrator).
    [HttpDelete("{id:guid}")]
    [RequirePermission(Permission.DeleteCategories)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] string? reason,
        [FromServices] ICommandHandler<DeleteCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteCategoryCommand(id, reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [RequirePermission(Permission.DeleteCategories)]
    public async Task<IActionResult> Restore(
        Guid id,
        [FromServices] ICommandHandler<RestoreCategoryCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RestoreCategoryCommand(id), cancellationToken);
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

    // Listagem administrativa com filtro de delete lógico (ADR-038). Autenticada.
    [HttpGet("admin")]
    [RequirePermission(Permission.ViewCategories)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> ListForAdmin(
        [FromQuery] bool? activeOnly,
        [FromQuery] string? status,
        [FromServices] IQueryHandler<ListCategoriesForAdminQuery, IReadOnlyList<CategoryDto>> handler,
        CancellationToken cancellationToken)
    {
        var scope = AdminListStatusFilter.ParseScope(status);
        var result = await handler.HandleAsync(new ListCategoriesForAdminQuery(activeOnly, scope), cancellationToken);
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
