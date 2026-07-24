using Store.Application.Common.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

public sealed record OrderSummaryDto(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    MoneyDto Total,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    // Última atividade relevante do pedido (transição de status ou rastreio).
    DateTimeOffset UpdatedAt);
