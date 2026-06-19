using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Coupons.Dtos;
using Store.Domain.Coupons;

namespace Store.Application.Coupons.Queries;

public sealed record GetCouponByIdQuery(Guid CouponId) : IQuery<CouponDto>;

internal sealed class GetCouponByIdQueryHandler : IQueryHandler<GetCouponByIdQuery, CouponDto>
{
    private readonly ICouponRepository _coupons;

    public GetCouponByIdQueryHandler(ICouponRepository coupons)
    {
        _coupons = coupons;
    }

    public async Task<CouponDto> HandleAsync(GetCouponByIdQuery query, CancellationToken cancellationToken)
    {
        var coupon = await _coupons.GetByIdAsync(query.CouponId, cancellationToken)
            ?? throw new NotFoundException(nameof(Coupon), query.CouponId);
        return SearchCouponsQueryHandler.ToDto(coupon);
    }
}
