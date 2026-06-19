using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Admin.Dtos;
using Store.Application.Admin.Queries;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Roles administrativas disponíveis (rótulo, descrição, permissões) para o form
/// de usuários admin. Restrito a quem gerencia usuários (Administrator).
/// </summary>
[ApiController]
[Route("api/admin/roles")]
[RequirePermission(Permission.ManageAdminUsers)]
public sealed class RolesController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminRoleDto>>> List(
        [FromServices] IQueryHandler<ListRolesQuery, IReadOnlyList<AdminRoleDto>> handler,
        CancellationToken cancellationToken)
    {
        var roles = await handler.HandleAsync(new ListRolesQuery(), cancellationToken);
        return Ok(roles);
    }
}
