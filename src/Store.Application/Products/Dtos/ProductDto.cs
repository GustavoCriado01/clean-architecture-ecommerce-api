using Store.Application.Common.Dtos;

namespace Store.Application.Products.Dtos;

public sealed record ProductDto(
    Guid Id,
    string Name,
    string Description,
    string Sku,
    MoneyDto Price,
    MoneyDto? PromotionalPrice,
    MoneyDto EffectivePrice,
    int Stock,
    bool IsActive,
    Guid CategoryId,
    IReadOnlyList<ProductImageDto> Images,
    bool IsFavorite = false,
    int ReservedStock = 0,
    int AvailableStock = 0);
