using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

/// <summary>
/// Resumo enxuto de pedido para autocomplete administrativo — o admin localiza
/// o pedido por identificadores amigáveis (número, nome/e-mail do cliente) sem
/// precisar conhecer o GUID interno.
/// </summary>
public sealed record OrderLookupDto(
    Guid Id,
    string OrderNumber,
    string CustomerName,
    string CustomerEmail,
    OrderStatus Status,
    DateTime CreatedAt);
