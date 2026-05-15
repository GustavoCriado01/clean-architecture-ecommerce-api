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
    Guid CategoryId);
