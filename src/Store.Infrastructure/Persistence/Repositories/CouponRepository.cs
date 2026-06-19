using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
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

    public Task<Coupon?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Coupons.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code.Trim().ToUpperInvariant();
        // Delete lógico (ADR-038): code de cupom removido fica livre para reuso.
        return _db.Coupons.AnyAsync(c => c.Code == normalized && !c.IsDeleted, cancellationToken);
    }

    public async Task<PagedResult<Coupon>> SearchAsync(
        CouponFilters filters,
        PaginationRequest pagination,
        CancellationToken cancellationToken)
    {
        var query = filters.Scope switch
        {
            SoftDeleteScope.NotDeleted => _db.Coupons.AsNoTracking().Where(c => !c.IsDeleted),
            SoftDeleteScope.OnlyDeleted => _db.Coupons.AsNoTracking().Where(c => c.IsDeleted),
            _ => _db.Coupons.AsNoTracking().AsQueryable(),
        };

        if (!string.IsNullOrWhiteSpace(filters.Code))
        {
            // Postgres ILIKE para busca case-insensitive parcial.
            var pattern = $"%{filters.Code.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Code, pattern));
        }

        if (filters.IsActive is not null)
        {
            var flag = filters.IsActive.Value;
            query = query.Where(c => c.IsActive == flag);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(c => c.Code)
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Coupon>(items, pagination.Page, pagination.PageSize, total);
    }

    public void Add(Coupon coupon) => _db.Coupons.Add(coupon);

    public void Update(Coupon coupon) => _db.Coupons.Update(coupon);
}
