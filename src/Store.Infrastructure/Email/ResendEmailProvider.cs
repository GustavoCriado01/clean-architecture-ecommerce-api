using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;
using Store.Application.Common;

namespace Store.Infrastructure.Email;

/// <summary>
/// Provider real via Resend (https://resend.com). Faz <c>POST /emails</c> com
/// Bearer token. A API Key é configurada no <c>HttpClient</c> tipado (DI) e
/// NUNCA é logada. O HTML também não é logado por inteiro.
///
/// Classificação de erro:
/// <list type="bullet">
/// <item>2xx → sucesso, captura o <c>id</c> como ProviderMessageId.</item>
/// <item>4xx → falha permanente (não reprocessa).</item>
/// <item>5xx / timeout / rede → falha transitória (Hangfire reprocessa).</item>
/// </list>
/// </summary>
internal sealed class ResendEmailProvider : IEmailProvider
{
    private readonly HttpClient _http;
    private readonly EmailOptions _options;
    private readonly IResilienceExecutor _resilience;
    private readonly ILogger<ResendEmailProvider> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public ResendEmailProvider(
        HttpClient http,
        IOptions<EmailOptions> options,
        IResilienceExecutor resilience,
        ILogger<ResendEmailProvider> logger)
    {
        _http = http;
        _options = options.Value;
        _resilience = resilience;
        _logger = logger;
    }

    public string Name => EmailOptions.ResendProvider;

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var from = $"{_options.FromName} <{_options.FromEmail}>";
        var payload = new ResendSendRequest
        {
            From = from,
            To = new[] { message.To },
            Subject = message.Subject,
            Html = message.Html,
            Text = string.IsNullOrEmpty(message.Text) ? null : message.Text,
        };

        try
        {
            // ADR-039: timeout + retry com backoff via pipeline "email". Transitórios
            // (429/5xx) são lançados como TransientIntegrationException para a pipeline
            // re-tentar; permanentes (4xx) voltam como dado (sem retry).
            return await _resilience.ExecuteAsync(
                ResiliencePipelines.Email,
                "resend-send",
                async token =>
                {
                    using var response = await _http.PostAsJsonAsync("emails", payload, JsonOptions, token);

                    if (response.IsSuccessStatusCode)
                    {
                        var body = await response.Content.ReadFromJsonAsync<ResendSendResponse>(JsonOptions, token);
                        _logger.LogInformation(
                            "[Resend] Enviado para {To} (id={MessageId}).", message.To, body?.Id);
                        return EmailSendResult.Ok(body?.Id);
                    }

                    var raw = await response.Content.ReadAsStringAsync(token);
                    var error = $"Resend HTTP {(int)response.StatusCode}: {Truncate(raw, 500)}";
                    var transient = response.StatusCode == HttpStatusCode.TooManyRequests
                        || (int)response.StatusCode >= 500;

                    _logger.LogWarning(
                        "[Resend] Falha ao enviar para {To}. Status={Status} Transient={Transient}.",
                        message.To, (int)response.StatusCode, transient);

                    if (transient)
                        throw new TransientIntegrationException(error);

                    // 4xx (exceto 429): payload/config — não adianta repetir.
                    return EmailSendResult.Permanent(error);
                },
                cancellationToken);
        }
        catch (TransientIntegrationException ex)
        {
            // Retry da pipeline esgotado — Hangfire reprocessa o job depois.
            _logger.LogWarning("[Resend] Falha transitória persistente ao enviar para {To}.", message.To);
            return EmailSendResult.Transient(ex.Message);
        }
        catch (Exception ex)
        {
            // Rede/timeout/erro inesperado — vale reprocessar.
            _logger.LogWarning(ex, "[Resend] Erro ao enviar para {To}.", message.To);
            return EmailSendResult.Transient($"Erro ao enviar: {ex.Message}");
        }
    }

    private static string Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];

    private sealed class ResendSendRequest
    {
        [JsonPropertyName("from")] public string From { get; init; } = null!;
        [JsonPropertyName("to")] public string[] To { get; init; } = null!;
        [JsonPropertyName("subject")] public string Subject { get; init; } = null!;
        [JsonPropertyName("html")] public string? Html { get; init; }
        [JsonPropertyName("text")] public string? Text { get; init; }
    }

    private sealed class ResendSendResponse
    {
        [JsonPropertyName("id")] public string? Id { get; init; }
    }
}
