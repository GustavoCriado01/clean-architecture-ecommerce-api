namespace Store.Application.Seo;

/// <summary>Metadados de SEO de uma página.</summary>
public sealed record SeoSettingDto(
    string PageKey,
    string? Title,
    string? Description,
    string? OgImageUrl);

/// <summary>Todas as páginas conhecidas (preenchidas ou vazias), p/ admin e storefront.</summary>
public sealed record SeoSettingsDto(IReadOnlyList<SeoSettingDto> Pages);
