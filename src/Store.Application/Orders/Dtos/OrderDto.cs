using Store.Application.Common.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

/// <summary>
/// Pedido como documento histórico (ADR-037): produto/preço/cliente/endereço/cupom/
/// frete são snapshots da compra, não o estado atual das entidades.
/// </summary>
public sealed record OrderDto(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    OrderCustomerDto Customer,
    OrderAddressDto ShippingAddress,
    IReadOnlyList<OrderItemDto> Items,
    MoneyDto Subtotal,
    MoneyDto ShippingCost,
    MoneyDto Discount,
    MoneyDto Total,
    string? CouponCode,
    OrderCouponDto? Coupon,
    OrderShippingDto Shipping,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    // Última atividade relevante do pedido (transição de status ou rastreio). Igual a
    // CreatedAt quando o pedido nunca foi alterado. Exibido como "Atualizado em…" na UI.
    DateTimeOffset UpdatedAt);
