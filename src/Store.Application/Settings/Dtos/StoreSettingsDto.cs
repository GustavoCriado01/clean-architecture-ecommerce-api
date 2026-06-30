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
    string? WebsiteUrl,
    StorefrontContentDto? Storefront = null);

/// <summary>
/// Conteúdo editável da vitrine: faixa de aviso e regras de parcelamento/Pix.
/// Compartilhado entre o DTO administrativo e o público (o storefront precisa
/// das regras de parcelamento para exibir no card e na PDP).
/// </summary>
public sealed record StorefrontContentDto(
    bool AnnouncementEnabled,
    string? AnnouncementText,
    int MaxInterestFreeInstallments,
    bool ShowPixPrice,
    int PixDiscountPercent);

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
    // Conteúdo editável da vitrine (faixa de aviso + parcelamento/Pix).
    StorefrontContentDto? Storefront = null,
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
