using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Common.Dtos;
using Store.Application.Coupons.Dtos;

namespace Store.Application.Coupons.Queries;

public sealed record SearchCouponsQuery(
    string? Code = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 20,
    // Delete lógico (ADR-038): por padrão a listagem operacional oculta removidos.
    SoftDeleteScope Scope = SoftDeleteScope.NotDeleted) : IQuery<PagedResult<CouponDto>>;

internal sealed class SearchCouponsQueryHandler
    : IQueryHandler<SearchCouponsQuery, PagedResult<CouponDto>>
{
    private readonly ICouponRepository _coupons;

    public SearchCouponsQueryHandler(ICouponRepository coupons)
    {
        _coupons = coupons;
    }

    public async Task<PagedResult<CouponDto>> HandleAsync(
        SearchCouponsQuery query,
        CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var filters = new CouponFilters(query.Code, query.IsActive, query.Scope);
        var result = await _coupons.SearchAsync(filters, pagination, cancellationToken);

        var dtos = result.Items.Select(ToDto).ToList();
        return new PagedResult<CouponDto>(dtos, result.Page, result.PageSize, result.TotalCount);
    }

    internal static CouponDto ToDto(Store.Domain.Coupons.Coupon c) =>
        new(
            c.Id,
            c.Code,
            c.Description,
            c.Type,
            c.Value,
            c.MinOrderAmount is null ? null : new MoneyDto(c.MinOrderAmount.Amount, c.MinOrderAmount.Currency),
            c.StartsAt,
            c.ExpiresAt,
            c.MaxUses,
            c.CurrentUses,
            c.IsActive,
            c.IsDeleted,
            c.DeletedAt,
            c.DeleteReason);
}
