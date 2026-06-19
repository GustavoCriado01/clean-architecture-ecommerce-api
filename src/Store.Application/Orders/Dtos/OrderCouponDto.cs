using Store.Application.Common.Dtos;
using Store.Domain.Coupons;

namespace Store.Application.Orders.Dtos;

/// <summary>Snapshot do cupom aplicado ao pedido (histórico).</summary>
public sealed record OrderCouponDto(
    string Code,
    CouponType Type,
    decimal Value,
    string? Description,
    MoneyDto DiscountAmount);
