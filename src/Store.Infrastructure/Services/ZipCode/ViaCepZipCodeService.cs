using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.ZipCode;

internal sealed class ViaCepZipCodeService : IZipCodeService
{
    private readonly HttpClient _http;
    private readonly IResilienceExecutor _resilience;
    private readonly ILogger<ViaCepZipCodeService> _logger;

    public ViaCepZipCodeService(
        HttpClient http,
        IResilienceExecutor resilience,
        ILogger<ViaCepZipCodeService> logger)
    {
        _http = http;
        _resilience = resilience;
        _logger = logger;
    }

    public async Task<ZipCodeLookupResult?> LookupAsync(string zipCode, CancellationToken cancellationToken)
    {
        var digits = new string((zipCode ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length != 8)
            return null;

        try
        {
            // ADR-039: timeout curto + retry transitório via pipeline "zipcode".
            return await _resilience.ExecuteAsync(
                ResiliencePipelines.ZipCode,
                "viacep-lookup",
                async token =>
                {
                    using var response = await _http.GetAsync($"{digits}/json/", token);
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        return null;

                    // 5xx vira HttpRequestException (transitório → retry pela pipeline).
                    response.EnsureSuccessStatusCode();

                    var payload = await response.Content.ReadFromJsonAsync<ViaCepResponse>(cancellationToken: token);
                    if (payload is null || payload.Erro == true)
                        return null;

                    return new ZipCodeLookupResult(
                        ZipCode: digits,
                        Street: payload.Logradouro ?? string.Empty,
                        Neighborhood: payload.Bairro ?? string.Empty,
                        City: payload.Localidade ?? string.Empty,
                        State: payload.Uf ?? string.Empty,
                        Country: "Brasil");
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            // ADR-039: CEP nunca bloqueia o checkout — fallback para preenchimento
            // manual (retorna null). Apenas log técnico, sem issue operacional.
            _logger.LogWarning(ex, "Falha/timeout ao consultar ViaCEP para {ZipCode} — fallback manual.", digits);
            return null;
        }
    }
}
