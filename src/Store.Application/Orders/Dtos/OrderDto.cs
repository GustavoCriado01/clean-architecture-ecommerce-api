using Store.Application.Common.Dtos;
using Store.Application.Customers.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

public sealed record OrderDto(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    AddressDto ShippingAddress,
    IReadOnlyList<OrderItemDto> Items,
    MoneyDto Subtotal,
    MoneyDto ShippingCost,
    MoneyDto Discount,
    MoneyDto Total,
    string? CouponCode,
    OrderStatus Status,
    DateTimeOffset CreatedAt);
