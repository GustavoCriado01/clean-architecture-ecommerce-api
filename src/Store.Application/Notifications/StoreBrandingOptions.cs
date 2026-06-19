using System.Text.RegularExpressions;

namespace Store.Application.Notifications;

/// <summary>
/// Identidade visual <b>white-label</b> da loja, lida via Options Pattern
/// (seção <c>Branding</c>). Mantida na Application (sem dependência de
/// infraestrutura) para que os e-mails sejam renderizados com a marca do
/// cliente sem acoplar handlers à camada de Infra.
///
/// Nenhum valor de marca é fixado em código: qualquer cliente personaliza por
/// configuração/variáveis de ambiente. Campos vazios caem nos defaults neutros
/// definidos em <see cref="Normalized"/>.
/// </summary>
public sealed class StoreBrandingOptions
{
    public const string SectionName = "Branding";

    /// <summary>Default neutro quando <see cref="StoreName"/> não é informado.</summary>
    public const string DefaultStoreName = "Sua Loja";
    public const string DefaultPrimaryColor = "#2563eb";
    public const string DefaultSecondaryColor = "#0f172a";

    public string? StoreName { get; set; }
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? SupportEmail { get; set; }
    public string? SupportPhone { get; set; }
    public string? WebsiteUrl { get; set; }

    /// <summary>
    /// Aplica os fallbacks e saneia cores inválidas, devolvendo uma cópia
    /// pronta para uso. Não muta a instância original (segura para singleton de
    /// options).
    /// </summary>
    public StoreBrandingOptions Normalized()
    {
        return new StoreBrandingOptions
        {
            StoreName = Trimmed(StoreName) ?? DefaultStoreName,
            LogoUrl = Trimmed(LogoUrl),
            PrimaryColor = SafeColor(PrimaryColor, DefaultPrimaryColor),
            SecondaryColor = SafeColor(SecondaryColor, DefaultSecondaryColor),
            SupportEmail = Trimmed(SupportEmail),
            SupportPhone = Trimmed(SupportPhone),
            WebsiteUrl = NormalizeUrl(WebsiteUrl),
        };
    }

    private static readonly Regex HexColor =
        new(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$", RegexOptions.Compiled);

    /// <summary>
    /// Aceita apenas hex (#rgb/#rrggbb); qualquer outra coisa cai no default.
    /// Evita que uma cor malformada/maliciosa vinda de config quebre o CSS
    /// inline ou injete conteúdo no atributo <c>style</c>.
    /// </summary>
    private static string SafeColor(string? value, string fallback)
    {
        var v = Trimmed(value);
        return v is not null && HexColor.IsMatch(v) ? v : fallback;
    }

    private static string? NormalizeUrl(string? value)
    {
        var v = Trimmed(value);
        if (v is null) return null;
        // Só aceitamos http/https — não embutimos esquemas perigosos em href.
        return v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? v.TrimEnd('/')
            : null;
    }

    private static string? Trimmed(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
