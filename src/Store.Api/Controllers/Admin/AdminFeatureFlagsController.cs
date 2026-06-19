using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.FeatureFlags.Commands;
using Store.Application.FeatureFlags.Dtos;
using Store.Application.FeatureFlags.Queries;

namespace Store.Api.Controllers.Admin;

/// <summary>
/// Controles operacionais / Feature Flags (ADR-046). Leitura por
/// <see cref="Permission.ViewFeatureFlags"/> (Administrator + Auditor); ligar/desligar
/// por <see cref="Permission.ManageFeatureFlags"/> (somente Administrator). Flag crítica
/// exige motivo; toda alteração é auditada. Nunca exposto ao cliente.
/// </summary>
[ApiController]
[Route("api/admin/feature-flags")]
[RequirePermission(Permission.ViewFeatureFlags)]
public sealed class AdminFeatureFlagsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FeatureFlagDto>>> List(
        [FromServices] IQueryHandler<ListFeatureFlagsQuery, IReadOnlyList<FeatureFlagDto>> handler,
        CancellationToken cancellationToken)
    {
        var flags = await handler.HandleAsync(new ListFeatureFlagsQuery(), cancellationToken);
        return Ok(flags);
    }

    [HttpGet("{key}")]
    public async Task<ActionResult<FeatureFlagDto>> Get(
        string key,
        [FromServices] IQueryHandler<GetFeatureFlagByKeyQuery, FeatureFlagDto> handler,
        CancellationToken cancellationToken)
    {
        var flag = await handler.HandleAsync(new GetFeatureFlagByKeyQuery(key), cancellationToken);
        return Ok(flag);
    }

    [HttpPut("{key}")]
    [RequirePermission(Permission.ManageFeatureFlags)]
    public async Task<IActionResult> Set(
        string key,
        [FromBody] SetFeatureFlagRequest request,
        [FromServices] ICommandHandler<SetFeatureFlagCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new SetFeatureFlagCommand(key, request.IsEnabled, request.Reason), cancellationToken);
        return NoContent();
    }
}

public sealed record SetFeatureFlagRequest(bool IsEnabled, string? Reason);
