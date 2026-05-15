using System.Text.Json.Serialization;

namespace Store.Infrastructure.Services.ZipCode;

internal sealed record ViaCepResponse(
    [property: JsonPropertyName("cep")] string? Cep,
    [property: JsonPropertyName("logradouro")] string? Logradouro,
    [property: JsonPropertyName("bairro")] string? Bairro,
    [property: JsonPropertyName("localidade")] string? Localidade,
    [property: JsonPropertyName("uf")] string? Uf,
    [property: JsonPropertyName("erro")] bool? Erro);
