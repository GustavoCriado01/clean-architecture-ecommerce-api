using Store.Application.Common.Dtos;

namespace Store.Application.Carts.Dtos;

public sealed record CartDto(
    Guid Id,
    Guid CustomerId,
    IReadOnlyList<CartItemDto> Items,
    MoneyDto Total);
