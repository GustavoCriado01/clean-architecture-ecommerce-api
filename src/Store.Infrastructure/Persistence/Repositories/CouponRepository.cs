using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Coupons;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class CouponRepository : ICouponRepository
{
    private readonly StoreDbContext _db;

    public CouponRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Coupon?> GetByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return _db.Coupons.FirstOrDefaultAsync(c => c.Code == normalized, cancellationToken);
    }

    public void Update(Coupon coupon) => _db.Coupons.Update(coupon);
}
