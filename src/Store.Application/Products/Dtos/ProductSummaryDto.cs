using Store.Application.Common.Dtos;

namespace Store.Application.Products.Dtos;

public sealed record ProductSummaryDto(
    Guid Id,
    string Name,
    string Sku,
    MoneyDto EffectivePrice,
    int Stock,
    bool IsActive,
    Guid CategoryId);
