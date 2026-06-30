using Store.Application.Common.Dtos;

namespace Store.Application.Products.Dtos;

public sealed record ProductSummaryDto(
    Guid Id,
    string Name,
    string Sku,
    MoneyDto EffectivePrice,
    int Stock,
    bool IsActive,
    Guid CategoryId,
    string? MainImageUrl,
    bool IsFavorite = false,
    int ReservedStock = 0,
    int AvailableStock = 0,
    // Delete lógico (ADR-038). Em listagens públicas sempre false (removidos são
    // filtrados); preenchido nas listagens administrativas para o badge "Removido".
    bool IsDeleted = false,
    DateTime? DeletedAt = null,
    string? DeleteReason = null,
    // Preço cheio e promocional (quando houver) — permitem ao storefront exibir
    // o desconto ("-X%") e o preço antigo riscado já na vitrine/listagem.
    MoneyDto? Price = null,
    MoneyDto? PromotionalPrice = null,
    // Avaliações (ADR-053): média e contagem para estrelas no card. 0/0 = sem avaliações.
    double RatingAverage = 0,
    int RatingCount = 0);
