using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Privacy.Commands;
using Store.Application.Privacy.Dtos;
using Store.Application.Privacy.Queries;

namespace Store.Api.Controllers;

/// <summary>
/// Área "Privacidade e dados" do cliente (LGPD, ADR-045). O cliente vê seus
/// consentimentos, altera o opt-in de marketing e solicita/cancela a exclusão da
/// conta. Cada cliente só acessa os próprios dados (o handler usa o usuário do token).
/// </summary>
[ApiController]
[Route("api/account/privacy")]
[Authorize(Policy = "CustomerOrAdmin")]
public sealed class AccountPrivacyController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PrivacyOverviewDto>> GetOverview(
        [FromServices] IQueryHandler<GetPrivacyOverviewQuery, PrivacyOverviewDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetPrivacyOverviewQuery(), cancellationToken);
        return Ok(dto);
    }

    [HttpPut("marketing-consent")]
    public async Task<IActionResult> UpdateMarketingConsent(
        [FromBody] UpdateMarketingConsentRequest request,
        [FromServices] ICommandHandler<UpdateMarketingConsentCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new UpdateMarketingConsentCommand(request.Accepts), cancellationToken);
        return NoContent();
    }

    [HttpPost("delete-request")]
    public async Task<ActionResult<object>> RequestDeletion(
        [FromBody] RequestAccountDeletionRequest request,
        [FromServices] ICommandHandler<RequestAccountDeletionCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var id = await handler.HandleAsync(
            new RequestAccountDeletionCommand(request.ConfirmationPhrase), cancellationToken);
        return Ok(new { id });
    }

    [HttpPost("delete-request/cancel")]
    public async Task<IActionResult> CancelDeletion(
        [FromServices] ICommandHandler<CancelAccountDeletionRequestCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new CancelAccountDeletionRequestCommand(), cancellationToken);
        return NoContent();
    }
}

public sealed record UpdateMarketingConsentRequest(bool Accepts);
public sealed record RequestAccountDeletionRequest(string ConfirmationPhrase);
