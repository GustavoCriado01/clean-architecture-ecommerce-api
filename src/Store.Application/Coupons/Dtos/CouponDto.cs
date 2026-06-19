using Store.Application.Common.Dtos;
using Store.Domain.Coupons;

namespace Store.Application.Coupons.Dtos;

public sealed record CouponDto(
    Guid Id,
    string Code,
    string? Description,
    CouponType Type,
    decimal Value,
    MoneyDto? MinOrderAmount,
    DateTime? StartsAt,
    DateTime? ExpiresAt,
    int? MaxUses,
    int CurrentUses,
    bool IsActive,
    // Delete lógico (ADR-038). Mapeado por nome via Mapster a partir da entidade.
    bool IsDeleted = false,
    DateTime? DeletedAt = null,
    string? DeleteReason = null);
