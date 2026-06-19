using Store.Domain.Customers;

namespace Store.Application.Orders.Dtos;

/// <summary>
/// Snapshot do cliente no pedido (histórico). Retornado apenas para o dono do
/// pedido e para o Admin (RBAC) — nunca em endpoints públicos de rastreio.
/// </summary>
public sealed record OrderCustomerDto(
    string Name,
    string Email,
    string? Phone,
    string? Document,
    CustomerType? Type);
