using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Store.Api.Auth.Authorization;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Infrastructure.Options;

namespace Store.Api.Controllers.Integrations;

/// <summary>
/// Integração Melhor Envio (ADR-054). Conectar/desconectar exige
/// <see cref="Permission.ManageIntegrations"/>; ver status exige
/// <see cref="Permission.ViewIntegrations"/> (ambas só Administrator na v1). O
/// <c>callback</c> é ANÔNIMO — quem o chama é o redirect do navegador vindo do Melhor
/// Envio; a proteção é o <c>state</c> assinado, validado no serviço.
/// </summary>
[ApiController]
[Route("api/integrations/melhor-envio")]
public sealed class MelhorEnvioController : ControllerBase
{
    private readonly IMelhorEnvioAuthService _auth;

    public MelhorEnvioController(IMelhorEnvioAuthService auth) => _auth = auth;

    /// <summary>Devolve a URL de autorização para o Admin abrir e conceder acesso.</summary>
    [HttpGet("authorize-url")]
    [RequirePermission(Permission.ManageIntegrations)]
    public ActionResult<AuthorizeUrlResponse> AuthorizeUrl()
        => Ok(new AuthorizeUrlResponse(_auth.BuildAuthorizeUrl()));

    /// <summary>Status da conexão (sem expor tokens).</summary>
    [HttpGet("status")]
    [RequirePermission(Permission.ViewIntegrations)]
    public async Task<ActionResult<MelhorEnvioStatusDto>> Status(CancellationToken cancellationToken)
        => Ok(await _auth.GetStatusAsync(cancellationToken));

    /// <summary>Desconecta a loja do Melhor Envio (remove a credencial).</summary>
    [HttpPost("disconnect")]
    [RequirePermission(Permission.ManageIntegrations)]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        await _auth.DisconnectAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Callback OAuth: o Melhor Envio redireciona o navegador para cá com <c>code</c> e
    /// <c>state</c>. Troca o code por tokens e redireciona/confirma. Anônimo por natureza.
    /// </summary>
    [HttpGet("callback")]
    [AllowAnonymous]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromServices] IOptions<MelhorEnvioOptions> options,
        CancellationToken cancellationToken)
    {
        try
        {
            await _auth.HandleCallbackAsync(code ?? string.Empty, state ?? string.Empty, cancellationToken);
        }
        catch (BusinessRuleException ex)
        {
            return HtmlResult($"<h1>Não foi possível conectar</h1><p>{System.Net.WebUtility.HtmlEncode(ex.Message)}</p>");
        }
        catch (TransientIntegrationException)
        {
            return HtmlResult("<h1>Serviço indisponível</h1><p>Melhor Envio temporariamente indisponível. Tente novamente.</p>");
        }

        var redirect = options.Value.PostConnectRedirectUrl;
        if (!string.IsNullOrWhiteSpace(redirect))
            return Redirect(AppendConnected(redirect));

        return HtmlResult("<h1>✅ Melhor Envio conectado</h1><p>Você já pode voltar ao painel administrativo.</p>");
    }

    private static string AppendConnected(string url)
        => url + (url.Contains('?') ? "&" : "?") + "connected=true";

    private ContentResult HtmlResult(string body) => new()
    {
        StatusCode = 200,
        ContentType = "text/html; charset=utf-8",
        Content = $"<!doctype html><html lang=\"pt-br\"><meta charset=\"utf-8\">" +
                  $"<body style=\"font-family:system-ui;max-width:32rem;margin:4rem auto;text-align:center\">{body}</body></html>",
    };
}

public sealed record AuthorizeUrlResponse(string Url);
