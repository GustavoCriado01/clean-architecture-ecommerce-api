using Store.Application.Common.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

/// <summary>Item do pedido — todos os dados são SNAPSHOT do momento da compra (ADR-037).</summary>
public sealed record OrderItemDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string ProductSku,
    string? ProductImageUrl,
    string? ProductCategoryName,
    MoneyDto UnitPrice,
    MoneyDto OriginalUnitPrice,
    MoneyDto? PromotionalUnitPrice,
    PriceSource PriceSource,
    int Quantity,
    MoneyDto LineTotal);
