using Store.Application.Products.Dtos;
using Store.Domain.Promotions;

namespace Store.Application.Promotions.Dtos;

/// <summary>Banner da vitrine, como visto/editado pelo admin (enum serializado como string).</summary>
public sealed record BannerDto(
    Guid Id,
    BannerPlacement Placement,
    string Title,
    string? Subtitle,
    string? CtaLabel,
    string? CtaUrl,
    string? ImageUrl,
    int SortOrder,
    bool IsEnabled,
    DateTime? StartsAt,
    DateTime? EndsAt,
    int? ModalDelaySeconds,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Banner exposto ao storefront (sem campos administrativos).</summary>
public sealed record PublicBannerDto(
    Guid Id,
    BannerPlacement Placement,
    string Title,
    string? Subtitle,
    string? CtaLabel,
    string? CtaUrl,
    string? ImageUrl,
    int? ModalDelaySeconds);

/// <summary>Banners ativos agrupados por posição, para a home pública.</summary>
public sealed record PublicPromotionsDto(
    IReadOnlyList<PublicBannerDto> Hero,
    IReadOnlyList<PublicBannerDto> PromoStrip,
    PublicBannerDto? Modal);

/// <summary>
/// Produtos curados por seção, já resolvidos em resumos (com nome/preço/imagem).
/// Seção vazia = storefront cai no comportamento automático. Usado por admin e público.
/// </summary>
public sealed record FeaturedSectionsDto(
    IReadOnlyList<ProductSummaryDto> Offers,
    IReadOnlyList<ProductSummaryDto> Featured);
