using Store.Application.Common.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

public sealed record OrderSummaryDto(
    Guid Id,
    string OrderNumber,
    MoneyDto Total,
    OrderStatus Status,
    DateTimeOffset CreatedAt);
