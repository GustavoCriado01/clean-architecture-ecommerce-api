using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Privacy.Commands;
using Store.Application.Privacy.Dtos;
using Store.Application.Privacy.Queries;
using Store.Domain.Privacy;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Solicitações LGPD (ADR-045). Leitura por <see cref="Permission.ViewDataPrivacy"/>
/// (Administrator + Auditor); aprovar/rejeitar por <see cref="Permission.ManageDataPrivacy"/>
/// (somente Administrator). Aprovar dispara a anonimização do cliente. Nunca exposto ao cliente.
/// </summary>
[ApiController]
[Route("api/admin/data-privacy-requests")]
[RequirePermission(Permission.ViewDataPrivacy)]
public sealed class AdminDataPrivacyController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<DataPrivacyRequestDto>>> Search(
        [FromQuery] DataPrivacyRequestStatus? status,
        [FromQuery] DataPrivacyRequestType? type,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchDataPrivacyRequestsQuery, PagedResult<DataPrivacyRequestDto>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SearchDataPrivacyRequestsQuery(
                status, type, dateFrom, dateTo,
                page > 0 ? page : 1,
                pageSize > 0 ? pageSize : 20),
            cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DataPrivacyRequestDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetDataPrivacyRequestByIdQuery, DataPrivacyRequestDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetDataPrivacyRequestByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost("{id:guid}/approve")]
    [RequirePermission(Permission.ManageDataPrivacy)]
    public async Task<IActionResult> Approve(
        Guid id,
        [FromBody] ApproveDataPrivacyRequest? request,
        [FromServices] ICommandHandler<ApproveDataPrivacyRequestCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new ApproveDataPrivacyRequestCommand(id, request?.Notes), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reject")]
    [RequirePermission(Permission.ManageDataPrivacy)]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectDataPrivacyRequest request,
        [FromServices] ICommandHandler<RejectDataPrivacyRequestCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new RejectDataPrivacyRequestCommand(id, request.Reason), cancellationToken);
        return NoContent();
    }
}

public sealed record ApproveDataPrivacyRequest(string? Notes);
public sealed record RejectDataPrivacyRequest(string Reason);
