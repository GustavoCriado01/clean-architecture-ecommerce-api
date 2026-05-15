namespace Store.Infrastructure.Options;

public sealed class ViaCepOptions
{
    public const string SectionName = "ViaCep";

    public string BaseUrl { get; set; } = "https://viacep.com.br/ws/";
    public int TimeoutSeconds { get; set; } = 5;
}
