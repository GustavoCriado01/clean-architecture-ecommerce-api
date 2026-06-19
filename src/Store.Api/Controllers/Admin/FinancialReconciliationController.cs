using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Finance.Commands;
using Store.Application.Finance.Dtos;
using Store.Application.Finance.Queries;
using Store.Domain.Finance;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Reconciliação Financeira / Fechamento (ADR-042): compara o que o e-commerce registrou
/// com o que o gateway confirmou/liquidou, separando taxa (esperada) de divergência real.
/// Leitura por <see cref="Permission.ViewFinancialReconciliation"/>; executar/revisar por
/// <see cref="Permission.ManageFinancialReconciliation"/> (Administrator e Financeiro).
/// NUNCA exposto ao cliente. Distinto da reconciliação de cobrança incerta (ADR-039).
/// </summary>
[ApiController]
[Route("api/admin/financial-reconciliation")]
[RequirePermission(Permission.ViewFinancialReconciliation)]
public sealed class FinancialReconciliationController : ControllerBase
{
    // ---- Execuções (runs) -------------------------------------------------

    [HttpPost("runs")]
    [RequirePermission(Permission.ManageFinancialReconciliation)]
    public async Task<ActionResult<object>> Run(
        [FromBody] RunReconciliationRequest request,
        [FromServices] ICommandHandler<RunFinancialReconciliationCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var runId = await handler.HandleAsync(
            new RunFinancialReconciliationCommand(request.Provider, request.PeriodStart, request.PeriodEnd),
            cancellationToken);
        return CreatedAtAction(nameof(GetRun), new { id = runId }, new { id = runId });
    }

    [HttpGet("runs")]
    public async Task<ActionResult<PagedResponse<FinancialReconciliationRunDto>>> SearchRuns(
        [FromQuery] string? provider,
        [FromQuery] FinancialReconciliationStatus? status,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchFinancialReconciliationRunsQuery, PagedResult<FinancialReconciliationRunDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchFinancialReconciliationRunsQuery(
            provider, status, from, to, page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("runs/{id:guid}")]
    public async Task<ActionResult<FinancialReconciliationRunDto>> GetRun(
        Guid id,
        [FromServices] IQueryHandler<GetFinancialReconciliationRunByIdQuery, FinancialReconciliationRunDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetFinancialReconciliationRunByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpGet("runs/{id:guid}/items")]
    public async Task<ActionResult<PagedResponse<FinancialReconciliationItemDto>>> SearchItems(
        Guid id,
        [FromQuery] FinancialDivergenceType? divergenceType,
        [FromQuery] FinancialDivergenceSeverity? severity,
        [FromQuery] FinancialReconciliationItemStatus? status,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchFinancialReconciliationItemsQuery, PagedResult<FinancialReconciliationItemDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchFinancialReconciliationItemsQuery(
            id, divergenceType, severity, status, page > 0 ? page : 1, pageSize > 0 ? pageSize : 20);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    // ---- Itens (divergências) --------------------------------------------

    [HttpGet("items/{id:guid}")]
    public async Task<ActionResult<FinancialReconciliationItemDto>> GetItem(
        Guid id,
        [FromServices] IQueryHandler<GetFinancialReconciliationItemByIdQuery, FinancialReconciliationItemDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetFinancialReconciliationItemByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("items/{id:guid}/review")]
    [RequirePermission(Permission.ManageFinancialReconciliation)]
    public async Task<IActionResult> Review(
        Guid id,
        [FromBody] ReconciliationItemNoteRequest? request,
        [FromServices] ICommandHandler<ReviewFinancialReconciliationItemCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ReviewFinancialReconciliationItemCommand(id, request?.Note), cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{id:guid}/ignore")]
    [RequirePermission(Permission.ManageFinancialReconciliation)]
    public async Task<IActionResult> Ignore(
        Guid id,
        [FromBody] ReconciliationItemNoteRequest? request,
        [FromServices] ICommandHandler<IgnoreFinancialReconciliationItemCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new IgnoreFinancialReconciliationItemCommand(id, request?.Note), cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{id:guid}/resolve")]
    [RequirePermission(Permission.ManageFinancialReconciliation)]
    public async Task<IActionResult> Resolve(
        Guid id,
        [FromBody] ReconciliationItemNoteRequest? request,
        [FromServices] ICommandHandler<ResolveFinancialReconciliationItemCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ResolveFinancialReconciliationItemCommand(id, request?.Note), cancellationToken);
        return NoContent();
    }
}

public sealed record RunReconciliationRequest(string? Provider, DateTime PeriodStart, DateTime PeriodEnd);
public sealed record ReconciliationItemNoteRequest(string? Note);
