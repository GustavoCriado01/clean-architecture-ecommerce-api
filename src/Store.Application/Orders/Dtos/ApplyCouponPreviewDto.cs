using Store.Application.Common.Dtos;

namespace Store.Application.Orders.Dtos;

public sealed record ApplyCouponPreviewDto(
    bool IsValid,
    string? InvalidReason,
    MoneyDto Subtotal,
    MoneyDto Discount,
    MoneyDto Total);
