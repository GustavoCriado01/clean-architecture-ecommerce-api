using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Store.Application.Abstractions.Messaging;
using Store.Application.Newsletter;

namespace Store.Api.Controllers;

/// <summary>
/// Inscrição na newsletter da loja (ADR-052). Público. A inscrição emite um cupom
/// de boas-vindas (primeira compra) e devolve o código para exibição imediata.
/// </summary>
[ApiController]
[Route("api/newsletter")]
[AllowAnonymous]
public sealed class NewsletterController : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<NewsletterSubscriptionDto>> Subscribe(
        [FromBody] SubscribeNewsletterCommand command,
        [FromServices] ICommandHandler<SubscribeNewsletterCommand, NewsletterSubscriptionDto> handler,
        CancellationToken cancellationToken)
        => Ok(await handler.HandleAsync(command, cancellationToken));
}
