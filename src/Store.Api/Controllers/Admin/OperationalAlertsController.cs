using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Operations.Commands;
using Store.Application.Operations.Dtos;
using Store.Application.Operations.Queries;
using Store.Domain.Operations;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Central de Alertas Operacionais (ADR-041): visibilidade acionável do que precisa
/// de atenção (pedidos travados, jobs falhando, integrações com erro, estoque baixo,
/// issues abertas…). Leitura por <see cref="Permission.ViewOperationalAlerts"/>;
/// ações (acknowledge/resolve/ignore) por <see cref="Permission.ManageOperationalAlerts"/>
/// (somente Administrator na v1). NUNCA exposto ao cliente.
/// </summary>
[ApiController]
[Route("api/admin/operational-alerts")]
[RequirePermission(Permission.ViewOperationalAlerts)]
public sealed class OperationalAlertsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<OperationalAlertDto>>> Search(
        [FromQuery] OperationalAlertStatus? status,
        [FromQuery] OperationalAlertSeverity? severity,
        [FromQuery] OperationalAlertType? type,
        [FromQuery] string? source,
        [FromQuery] string? entityType,
        [FromQuery] string? entityId,
        [FromQuery] Guid? orderId,
        [FromQuery] string? providerName,
        [FromQuery] string? jobName,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? search,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchOperationalAlertsQuery, PagedResult<OperationalAlertDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchOperationalAlertsQuery(
            status, severity, type, source, entityType, entityId, orderId, providerName, jobName,
            from, to, search, page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("summary")]
    public async Task<ActionResult<OperationalAlertSummaryDto>> Summary(
        [FromServices] IQueryHandler<GetOperationalAlertSummaryQuery, OperationalAlertSummaryDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOperationalAlertSummaryQuery(), cancellationToken);
        return Ok(dto);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OperationalAlertDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetOperationalAlertByIdQuery, OperationalAlertDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOperationalAlertByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/acknowledge")]
    [RequirePermission(Permission.ManageOperationalAlerts)]
    public async Task<IActionResult> Acknowledge(
        Guid id,
        [FromServices] ICommandHandler<AcknowledgeOperationalAlertCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new AcknowledgeOperationalAlertCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/resolve")]
    [RequirePermission(Permission.ManageOperationalAlerts)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] ResolveAlertRequest? request,
        [FromServices] ICommandHandler<ResolveOperationalAlertCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ResolveOperationalAlertCommand(id, request?.Note), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/ignore")]
    [RequirePermission(Permission.ManageOperationalAlerts)]
    public async Task<IActionResult> Ignore(
        Guid id,
        [FromBody] IgnoreAlertRequest? request,
        [FromServices] ICommandHandler<IgnoreOperationalAlertCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new IgnoreOperationalAlertCommand(id, request?.Note), cancellationToken);
        return NoContent();
    }
}

public sealed record ResolveAlertRequest(string? Note);
public sealed record IgnoreAlertRequest(string? Note);
