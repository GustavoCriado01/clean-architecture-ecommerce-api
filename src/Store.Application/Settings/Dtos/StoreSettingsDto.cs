namespace Store.Application.Settings.Dtos;

/// <summary>Configuração white-label da loja, como editada pelo admin.</summary>
public sealed record StoreSettingsDto(
    string? StoreName,
    string? LogoUrl,
    string? HomeHeroImageUrl,
    string? PrimaryColor,
    string? SecondaryColor,
    string? SupportEmail,
    string? SupportPhone,
    string? WebsiteUrl);

/// <summary>
/// Subconjunto público da identidade, exposto sem autenticação para o
/// storefront (header e home). Não inclui contatos administrativos.
/// </summary>
public sealed record PublicStoreSettingsDto(
    string? StoreName,
    string? LogoUrl,
    string? HomeHeroImageUrl,
    string? PrimaryColor,
    string? SecondaryColor,
    // Bloco operacional (ADR-046): flags PÚBLICAS necessárias à UX da Store.
    PublicOperationalFlagsDto? Operational = null);

/// <summary>
/// Estado operacional público (feature flags) para a Store decidir UX. Apenas flags
/// marcadas como públicas no catálogo — nunca a lista completa/interna (ADR-046).
/// </summary>
public sealed record PublicOperationalFlagsDto(
    bool PaymentsEnabled,
    bool FastCheckoutEnabled,
    bool ShippingQuoteEnabled,
    bool FallbackEstimatedQuoteEnabled,
    bool CheckoutEnabled,
    bool CartEnabled,
    bool MaintenanceMode);
