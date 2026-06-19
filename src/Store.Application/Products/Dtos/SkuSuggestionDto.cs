namespace Store.Application.Products.Dtos;

public sealed record SkuSuggestionDto(
    Guid ProductId,
    string Sku,
    string ProductName,
    bool IsActive);
