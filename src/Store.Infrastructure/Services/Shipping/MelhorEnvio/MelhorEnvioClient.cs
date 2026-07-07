using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Common;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping.MelhorEnvio;

/// <summary>
/// Cliente HTTP tipado do Melhor Envio (ADR-054). Nesta fase cobre o OAuth
/// (<c>/oauth/token</c>); os endpoints de cotação/envio (<c>/api/v2/me/...</c>) entram
/// nas Fases 3–4. BaseAddress/User-Agent/timeout são configurados no DI a partir de
/// <see cref="MelhorEnvioOptions"/>. NUNCA loga segredos nem corpo de resposta com token.
/// </summary>
internal sealed class MelhorEnvioClient
{
    private readonly HttpClient _http;
    private readonly IOptionsMonitor<MelhorEnvioOptions> _options;
    private readonly ILogger<MelhorEnvioClient> _logger;

    public MelhorEnvioClient(
        HttpClient http,
        IOptionsMonitor<MelhorEnvioOptions> options,
        ILogger<MelhorEnvioClient> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    /// <summary>Troca o authorization code por tokens (grant_type=authorization_code).</summary>
    public Task<MelhorEnvioTokenResponse> ExchangeCodeAsync(string code, CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        return PostTokenAsync(new
        {
            grant_type = "authorization_code",
            client_id = opt.ClientId,
            client_secret = opt.ClientSecret,
            redirect_uri = opt.RedirectUri,
            code,
        }, cancellationToken);
    }

    /// <summary>Renova os tokens (grant_type=refresh_token).</summary>
    public Task<MelhorEnvioTokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        return PostTokenAsync(new
        {
            grant_type = "refresh_token",
            client_id = opt.ClientId,
            client_secret = opt.ClientSecret,
            refresh_token = refreshToken,
            scope = opt.Scopes,
        }, cancellationToken);
    }

    /// <summary>
    /// Cota o frete via <c>POST /api/v2/me/shipment/calculate</c> (Bearer). Retorna as
    /// opções de serviço (algumas podem vir com <c>error</c> — sem preço).
    /// </summary>
    public async Task<IReadOnlyList<MelhorEnvioQuoteOption>> CalculateAsync(
        string accessToken, object payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v2/me/shipment/calculate")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new TransientIntegrationException("Falha de comunicação com o Melhor Envio (cotação).");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var options = await response.Content.ReadFromJsonAsync<List<MelhorEnvioQuoteOption>>(cancellationToken);
                return options ?? new List<MelhorEnvioQuoteOption>();
            }

            _logger.LogWarning("Cotação Melhor Envio falhou (status {Status}).", (int)response.StatusCode);

            if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new TransientIntegrationException("Melhor Envio indisponível no momento (cotação).");

            throw new BusinessRuleException(
                "Não foi possível cotar o frete no Melhor Envio.", "melhor_envio_quote_failed");
        }
    }

    /// <summary>Adiciona o frete ao carrinho (<c>POST /api/v2/me/cart</c>). Retorna o id do item.</summary>
    public async Task<string> AddToCartAsync(string accessToken, object payload, CancellationToken cancellationToken)
    {
        using var response = await SendAuthedAsync(HttpMethod.Post, "api/v2/me/cart", accessToken, payload, cancellationToken);
        EnsureNonTransientSuccess(response, "melhor_envio_cart_failed");
        var item = await response.Content.ReadFromJsonAsync<CartItemResponse>(cancellationToken);
        if (item is null || string.IsNullOrWhiteSpace(item.Id))
            throw new BusinessRuleException("Resposta do carrinho Melhor Envio inválida.", "melhor_envio_cart_failed");
        return item.Id;
    }

    /// <summary>Compra a etiqueta com saldo (<c>POST /api/v2/me/shipment/checkout</c>).</summary>
    public async Task CheckoutAsync(string accessToken, string cartId, CancellationToken cancellationToken)
    {
        using var response = await SendAuthedAsync(HttpMethod.Post, "api/v2/me/shipment/checkout",
            accessToken, new { orders = new[] { cartId } }, cancellationToken);
        EnsureNonTransientSuccess(response, "melhor_envio_checkout_failed");
    }

    /// <summary>Gera a etiqueta (<c>POST /api/v2/me/shipment/generate</c>). Retorna o rastreio se disponível.</summary>
    public async Task<string?> GenerateAsync(string accessToken, string cartId, CancellationToken cancellationToken)
    {
        using var response = await SendAuthedAsync(HttpMethod.Post, "api/v2/me/shipment/generate",
            accessToken, new { orders = new[] { cartId } }, cancellationToken);
        EnsureNonTransientSuccess(response, "melhor_envio_generate_failed");

        // Resposta: { "<cartId>": { "tracking": "..." } } — rastreio é best-effort.
        try
        {
            var map = await response.Content.ReadFromJsonAsync<Dictionary<string, GenerateEntry>>(cancellationToken);
            if (map is not null && map.TryGetValue(cartId, out var entry))
                return entry.Tracking;
        }
        catch
        {
            // Formato inesperado não invalida a criação — segue sem rastreio.
        }
        return null;
    }

    /// <summary>Cancela a etiqueta (<c>POST /api/v2/me/shipment/cancel</c>).</summary>
    public async Task CancelAsync(string accessToken, string shipmentId, CancellationToken cancellationToken)
    {
        using var response = await SendAuthedAsync(HttpMethod.Post, "api/v2/me/shipment/cancel", accessToken,
            new { order = new { id = shipmentId, reason_id = "2", description = "Cancelamento do pedido" } },
            cancellationToken);
        EnsureNonTransientSuccess(response, "melhor_envio_cancel_failed");
    }

    private async Task<HttpResponseMessage> SendAuthedAsync(
        HttpMethod method, string path, string accessToken, object body, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            throw new TransientIntegrationException("Falha de comunicação com o Melhor Envio.");
        }
    }

    private void EnsureNonTransientSuccess(HttpResponseMessage response, string failCode)
    {
        if (response.IsSuccessStatusCode) return;

        _logger.LogWarning("Melhor Envio {Path} falhou (status {Status}).",
            response.RequestMessage?.RequestUri?.AbsolutePath, (int)response.StatusCode);

        if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new TransientIntegrationException("Melhor Envio indisponível no momento.");

        throw new BusinessRuleException("Operação de envio recusada pelo Melhor Envio.", failCode);
    }

    private async Task<MelhorEnvioTokenResponse> PostTokenAsync(object body, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("oauth/token", body, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Rede/timeout: transitório — a pipeline/caller decide re-tentar.
            throw new TransientIntegrationException("Falha de comunicação com o Melhor Envio (OAuth).");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var dto = await response.Content.ReadFromJsonAsync<MelhorEnvioTokenResponse>(cancellationToken);
                if (dto is null || string.IsNullOrWhiteSpace(dto.AccessToken) || string.IsNullOrWhiteSpace(dto.RefreshToken))
                    throw new BusinessRuleException("Resposta OAuth do Melhor Envio inválida.", "melhor_envio_oauth_failed");
                return dto;
            }

            _logger.LogWarning("OAuth do Melhor Envio falhou (status {Status}).", (int)response.StatusCode);

            // 5xx (e 429) são transitórios; 4xx (invalid_grant/invalid_client) exigem reautorização.
            if ((int)response.StatusCode >= 500 || response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new TransientIntegrationException("Melhor Envio indisponível no momento (OAuth).");

            throw new BusinessRuleException(
                "Não foi possível autenticar no Melhor Envio. Reconecte a integração.",
                "melhor_envio_oauth_failed");
        }
    }
}

/// <summary>Resposta padrão do endpoint OAuth <c>/oauth/token</c>.</summary>
public sealed record MelhorEnvioTokenResponse(
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string RefreshToken);

/// <summary>Opção de serviço retornada pela cotação. <c>Price</c> é string ("18.50"); <c>Error</c> ≠ null indica indisponível.</summary>
public sealed record MelhorEnvioQuoteOption(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("price")] string? Price,
    [property: JsonPropertyName("delivery_time")] int? DeliveryTime,
    [property: JsonPropertyName("company")] MelhorEnvioCompany? Company,
    [property: JsonPropertyName("error")] string? Error);

public sealed record MelhorEnvioCompany(
    [property: JsonPropertyName("name")] string? Name);

/// <summary>Resposta do <c>POST /api/v2/me/cart</c> — id do item adicionado.</summary>
public sealed record CartItemResponse(
    [property: JsonPropertyName("id")] string? Id);

/// <summary>Entrada da resposta de <c>generate</c> (por item de carrinho).</summary>
public sealed record GenerateEntry(
    [property: JsonPropertyName("tracking")] string? Tracking);
