using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Auditing.Dtos;
using Store.Application.Auditing.Queries;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Trilha de auditoria administrativa (somente leitura). Acesso EXCLUSIVO ao
/// Auditor via <see cref="Permission.ViewAuditLog"/> — segregação de funções
/// (nem o Administrator acessa por padrão). Logs são imutáveis: não há escrita.
/// </summary>
[ApiController]
[Route("api/admin/audit-logs")]
[RequirePermission(Permission.ViewAuditLog)]
public sealed class AuditLogsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<AdminAuditLogSummaryDto>>> Search(
        [FromQuery] Guid? adminUserId,
        [FromQuery] AdminAuditAction? action,
        [FromQuery] AuditedEntityType? entityType,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchAuditLogsQuery, PagedResult<AdminAuditLogSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchAuditLogsQuery(
            adminUserId, action, entityType, dateFrom, dateTo, search,
            page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminAuditLogDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetAuditLogByIdQuery, AdminAuditLogDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetAuditLogByIdQuery(id), cancellationToken);
        return Ok(dto);
    }
}
