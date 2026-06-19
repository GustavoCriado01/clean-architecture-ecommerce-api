using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Store.Api.Settings;
using Store.Application.Abstractions.Messaging;
using Store.Application.Carts.Recovery.Commands;
using Store.Application.Carts.Recovery.Dtos;

namespace Store.Api.Controllers;

/// <summary>
/// Recuperação de carrinho abandonado a partir do link do e-mail. Público
/// (token-autenticado): valida o token, registra o clique e devolve o carrinho
/// para o storefront restaurar. Não expõe dados de outro cliente — o token é
/// opaco e o retorno traz apenas itens do carrinho associado.
/// </summary>
[ApiController]
[Route("api/store/cart")]
[AllowAnonymous]
public sealed class StoreCartRecoveryController : ControllerBase
{
    [HttpGet("recover")]
    [EnableRateLimiting(RateLimitingOptions.CartRecoverPolicy)]
    public async Task<IActionResult> Recover(
        [FromQuery] string? token,
        [FromServices] ICommandHandler<RecoverCartCommand, RecoverCartResultDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RecoverCartCommand(token ?? string.Empty), cancellationToken);

        return result.Outcome switch
        {
            RecoverCartOutcome.Valid => Ok(result.Cart),
            RecoverCartOutcome.Expired => StatusCode(StatusCodes.Status410Gone, new { outcome = "Expired" }),
            _ => NotFound(new { outcome = "Invalid" }),
        };
    }
}
