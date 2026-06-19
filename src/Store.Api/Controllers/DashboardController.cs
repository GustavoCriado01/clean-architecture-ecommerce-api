using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Dashboard.Dtos;
using Store.Application.Dashboard.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[RequirePermission(Permission.ViewDashboard)]
public sealed class DashboardController : ControllerBase
{
    /// <summary>
    /// Payload único do dashboard executivo. Toda a agregação é feita no banco.
    /// Aceita <c>from</c>/<c>to</c> (UTC); sem eles, usa os últimos 30 dias.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromServices] IQueryHandler<GetDashboardQuery, DashboardDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetDashboardQuery(from, to), cancellationToken);
        return Ok(dto);
    }
}
