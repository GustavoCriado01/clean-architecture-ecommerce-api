using Store.Application.Common;
using Store.Domain.Coupons;

namespace Store.Application.Abstractions.Persistence;

public interface ICouponRepository
{
    Task<Coupon?> GetByCodeAsync(string code, CancellationToken cancellationToken);
    Task<Coupon?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken);
    Task<PagedResult<Coupon>> SearchAsync(
        CouponFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
    void Add(Coupon coupon);
    void Update(Coupon coupon);
}
