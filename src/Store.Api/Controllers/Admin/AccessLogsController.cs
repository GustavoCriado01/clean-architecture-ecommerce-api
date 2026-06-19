using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Auditing.Dtos;
using Store.Application.Auditing.Queries;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Log de acesso/autenticação administrativa (somente leitura). Reaproveita a
/// permissão <see cref="Permission.ViewAuditLog"/> (segregação: somente Auditor).
/// Append-only — sem escrita.
/// </summary>
[ApiController]
[Route("api/admin/access-logs")]
[RequirePermission(Permission.ViewAuditLog)]
public sealed class AccessLogsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<AdminAccessLogDto>>> Search(
        [FromQuery] AdminAccessEvent? @event,
        [FromQuery] Guid? adminUserId,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchAdminAccessLogsQuery, PagedResult<AdminAccessLogDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchAdminAccessLogsQuery(
            @event, adminUserId, dateFrom, dateTo, search,
            page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }
}
