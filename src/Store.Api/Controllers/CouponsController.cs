using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Coupons.Commands;
using Store.Application.Coupons.Dtos;
using Store.Application.Coupons.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/coupons")]
[RequirePermission(Permission.ViewCoupons)]
public sealed class CouponsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CouponDto>>> Search(
        [FromQuery] string? code,
        [FromQuery] bool? isActive,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromServices] IQueryHandler<SearchCouponsQuery, PagedResult<CouponDto>>? handler = null,
        CancellationToken cancellationToken = default)
    {
        // Delete lógico (ADR-038): `status` controla o escopo de removidos; quando
        // ausente, mantém o comportamento legado (apenas o filtro isActive).
        var scope = AdminListStatusFilter.ParseScope(status);
        var query = new SearchCouponsQuery(code, isActive, page, pageSize, scope);
        var result = await handler!.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CouponDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetCouponByIdQuery, CouponDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetCouponByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost]
    [RequirePermission(Permission.ManageCoupons)]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateCouponCommand command,
        [FromServices] ICommandHandler<CreateCouponCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(command, cancellationToken);
        return Created($"/api/coupons/{id}", new { id });
    }

    [HttpPatch("{id:guid}/activate")]
    [RequirePermission(Permission.ManageCoupons)]
    public async Task<IActionResult> Activate(
        Guid id,
        [FromServices] ICommandHandler<ActivateCouponCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ActivateCouponCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:guid}/deactivate")]
    [RequirePermission(Permission.ManageCoupons)]
    public async Task<IActionResult> Deactivate(
        Guid id,
        [FromServices] ICommandHandler<DeactivateCouponCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeactivateCouponCommand(id), cancellationToken);
        return NoContent();
    }

    // Delete lógico (ADR-038): impede uso futuro, preserva snapshots de pedidos.
    // Apenas Administrador (DeleteCoupons herdada só pelo Administrator).
    [HttpDelete("{id:guid}")]
    [RequirePermission(Permission.DeleteCoupons)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] string? reason,
        [FromServices] ICommandHandler<DeleteCouponCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteCouponCommand(id, reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/restore")]
    [RequirePermission(Permission.DeleteCoupons)]
    public async Task<IActionResult> Restore(
        Guid id,
        [FromServices] ICommandHandler<RestoreCouponCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RestoreCouponCommand(id), cancellationToken);
        return NoContent();
    }
}
