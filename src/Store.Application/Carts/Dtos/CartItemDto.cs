using Store.Application.Common.Dtos;

namespace Store.Application.Carts.Dtos;

public sealed record CartItemDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    MoneyDto UnitPrice,
    int Quantity,
    MoneyDto LineTotal,
    // Delete lógico (ADR-038): false quando o produto foi removido/inativado após
    // entrar no carrinho. A Store deve exigir revisão e bloquear o checkout.
    bool IsAvailable = true);
