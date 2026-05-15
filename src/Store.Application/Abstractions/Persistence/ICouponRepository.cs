using Store.Domain.Coupons;

namespace Store.Application.Abstractions.Persistence;

public interface ICouponRepository
{
    Task<Coupon?> GetByCodeAsync(string code, CancellationToken cancellationToken);
    void Update(Coupon coupon);
}
