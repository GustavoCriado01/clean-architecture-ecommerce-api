using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Services.ZipCode;

internal sealed class ViaCepZipCodeService : IZipCodeService
{
    private readonly HttpClient _http;
    private readonly ILogger<ViaCepZipCodeService> _logger;

    public ViaCepZipCodeService(HttpClient http, ILogger<ViaCepZipCodeService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<ZipCodeLookupResult?> LookupAsync(string zipCode, CancellationToken cancellationToken)
    {
        var digits = new string((zipCode ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length != 8)
            return null;

        try
        {
            using var response = await _http.GetAsync($"{digits}/json/", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<ViaCepResponse>(cancellationToken: cancellationToken);
            if (payload is null || payload.Erro == true)
                return null;

            return new ZipCodeLookupResult(
                ZipCode: digits,
                Street: payload.Logradouro ?? string.Empty,
                Neighborhood: payload.Bairro ?? string.Empty,
                City: payload.Localidade ?? string.Empty,
                State: payload.Uf ?? string.Empty,
                Country: "Brasil");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Falha ao consultar ViaCEP para {ZipCode}.", digits);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Timeout ao consultar ViaCEP para {ZipCode}.", digits);
            return null;
        }
    }
}
