using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Messaging;
using Store.Application.Admin.Authorization;
using Store.Application.Emails.Commands;
using Store.Application.Emails.Dtos;
using Store.Application.Emails.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Templates de e-mail (admin): listagem para seleção e disparo de e-mail de
/// teste com um template real para um cliente real.
/// </summary>
[ApiController]
[Route("api/email-templates")]
[RequirePermission(Permission.ManageEmailTemplates)]
public sealed class EmailTemplatesController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EmailTemplateSummaryDto>>> List(
        [FromServices] IQueryHandler<ListEmailTemplatesQuery, IReadOnlyList<EmailTemplateSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListEmailTemplatesQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpPost("test-send")]
    public async Task<ActionResult<SendTestEmailResultDto>> TestSend(
        [FromBody] SendTestEmailCommand command,
        [FromServices] ICommandHandler<SendTestEmailCommand, SendTestEmailResultDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return Ok(result);
    }
}
