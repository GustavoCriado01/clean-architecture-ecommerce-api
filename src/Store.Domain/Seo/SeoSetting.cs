using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Seo;

/// <summary>
/// Metadados de SEO de uma página do storefront (título, descrição, imagem Open
/// Graph), editáveis pelo admin. Coleção identificada por <see cref="PageKey"/>
/// (catálogo conhecido em <see cref="SeoPages"/>). Todos os textos são opcionais;
/// a ausência de linha/valor faz o storefront cair nos defaults (nome da loja /
/// dados do produto).
/// </summary>
public sealed class SeoSetting : Entity
{
    public string PageKey { get; private set; } = null!;
    public string? Title { get; private set; }
    public string? Description { get; private set; }
    public string? OgImageUrl { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private SeoSetting() { }

    public SeoSetting(string pageKey, DateTime now)
    {
        PageKey = SeoPages.Normalize(pageKey);
        UpdatedAt = now;
    }

    public void Update(string? title, string? description, string? ogImageUrl, DateTime now)
    {
        Title = LimitedClean(title, 200, "Título");
        Description = LimitedClean(description, 320, "Descrição");
        OgImageUrl = ValidateUrl(ogImageUrl);
        UpdatedAt = now;
    }

    private static string? ValidateUrl(string? value)
    {
        var v = Clean(value);
        if (v is null) return null;
        var ok = v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!ok) throw new DomainException("Imagem OG deve ser uma URL http(s)://.");
        if (v.Length > 2048) throw new DomainException("URL da imagem OG excede 2048 caracteres.");
        return v;
    }

    private static string? LimitedClean(string? value, int max, string field)
    {
        var v = Clean(value);
        if (v is not null && v.Length > max) throw new DomainException($"{field} excede {max} caracteres.");
        return v;
    }

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Catálogo de páginas que aceitam SEO editável.</summary>
public static class SeoPages
{
    public const string Home = "home";
    public const string Catalog = "catalog";
    public const string Product = "product";

    public static readonly IReadOnlyList<string> All = new[] { Home, Catalog, Product };

    public static string Normalize(string? pageKey)
    {
        var key = pageKey?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key) || !All.Contains(key))
            throw new DomainException($"Página de SEO inválida: '{pageKey}'.");
        return key;
    }
}
