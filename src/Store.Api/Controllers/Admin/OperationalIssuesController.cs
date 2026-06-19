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
/// Fila de problemas operacionais (ADR-034): inconsistências do fluxo de
/// pedido/pagamento/frete que podem exigir resolução manual. Acesso por
/// <see cref="Permission.ViewOperationalIssues"/> (leitura) e
/// <see cref="Permission.ManageOperationalIssues"/> (ações). NUNCA exposto ao cliente.
/// </summary>
[ApiController]
[Route("api/admin/operational-issues")]
[RequirePermission(Permission.ViewOperationalIssues)]
public sealed class OperationalIssuesController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<OperationalIssueDto>>> Search(
        [FromQuery] OperationalIssueStatus? status,
        [FromQuery] OperationalIssueType? type,
        [FromQuery] OperationalIssueSeverity? severity,
        [FromQuery] Guid? orderId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchOperationalIssuesQuery, PagedResult<OperationalIssueDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchOperationalIssuesQuery(
            status, type, severity, orderId,
            page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OperationalIssueDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetOperationalIssueByIdQuery, OperationalIssueDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOperationalIssueByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/resolve")]
    [RequirePermission(Permission.ManageOperationalIssues)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] ResolveIssueRequest request,
        [FromServices] ICommandHandler<ResolveOperationalIssueCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ResolveOperationalIssueCommand(id, request.Resolution), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/ignore")]
    [RequirePermission(Permission.ManageOperationalIssues)]
    public async Task<IActionResult> Ignore(
        Guid id,
        [FromBody] IgnoreIssueRequest request,
        [FromServices] ICommandHandler<IgnoreOperationalIssueCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new IgnoreOperationalIssueCommand(id, request.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/retry")]
    [RequirePermission(Permission.ManageOperationalIssues)]
    public async Task<IActionResult> Retry(
        Guid id,
        [FromServices] ICommandHandler<RetryOperationalIssueCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RetryOperationalIssueCommand(id), cancellationToken);
        return NoContent();
    }
}

public sealed record ResolveIssueRequest(string Resolution);
public sealed record IgnoreIssueRequest(string Reason);
