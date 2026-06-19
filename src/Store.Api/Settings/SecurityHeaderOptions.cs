namespace Store.Api.Settings;

/// <summary>
/// Headers de segurança HTTP (seção <c>Security</c>). Defaults conservadores e
/// compatíveis com uma API JSON. A CSP é estrita por padrão (a API não serve
/// HTML, exceto o Swagger em Dev — que é isento). HSTS só deve ser ligado em
/// produção sob HTTPS.
/// </summary>
public sealed class SecurityHeaderOptions
{
    public const string SectionName = "Security";

    /// <summary>Liga o HSTS (apenas produção/HTTPS).</summary>
    public bool Hsts { get; set; }

    public string FrameOptions { get; set; } = "DENY";
    public string ReferrerPolicy { get; set; } = "no-referrer";
    public string PermissionsPolicy { get; set; } = "camera=(), microphone=(), geolocation=(), browsing-topics=()";

    /// <summary>
    /// CSP aplicada às respostas (exceto Swagger). Conservadora: a API devolve
    /// JSON, então <c>default-src 'none'</c> é seguro. Vazio desliga a CSP.
    /// </summary>
    public string? ContentSecurityPolicy { get; set; } =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
}
