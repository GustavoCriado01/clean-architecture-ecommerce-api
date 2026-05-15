using Store.Application.Common.Dtos;

namespace Store.Application.Carts.Dtos;

public sealed record CartItemDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    MoneyDto UnitPrice,
    int Quantity,
    MoneyDto LineTotal);
