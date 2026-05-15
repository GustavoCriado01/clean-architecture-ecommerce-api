using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Mapping;
using Store.Application.Orders.Dtos;
using Store.Domain.Carts;
using Store.Domain.Coupons;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Application.Orders.Queries;

public sealed record ApplyCouponPreviewQuery(Guid CartId, string CouponCode) : IQuery<ApplyCouponPreviewDto>;

internal sealed class ApplyCouponPreviewQueryValidator : AbstractValidator<ApplyCouponPreviewQuery>
{
    public ApplyCouponPreviewQueryValidator()
    {
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.CouponCode).NotEmpty().MaximumLength(50);
    }
}

internal sealed class ApplyCouponPreviewQueryHandler : IQueryHandler<ApplyCouponPreviewQuery, ApplyCouponPreviewDto>
{
    private readonly ICartRepository _carts;
    private readonly ICouponRepository _coupons;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<ApplyCouponPreviewQuery> _validator;

    public ApplyCouponPreviewQueryHandler(
        ICartRepository carts,
        ICouponRepository coupons,
        IDateTimeProvider clock,
        IValidator<ApplyCouponPreviewQuery> validator)
    {
        _carts = carts;
        _coupons = coupons;
        _clock = clock;
        _validator = validator;
    }

    public async Task<ApplyCouponPreviewDto> HandleAsync(ApplyCouponPreviewQuery query, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var cart = await _carts.GetByIdAsync(query.CartId, cancellationToken)
            ?? throw new NotFoundException(nameof(Cart), query.CartId);

        var subtotal = cart.Total;
        var coupon = await _coupons.GetByCodeAsync(query.CouponCode.Trim().ToUpperInvariant(), cancellationToken);

        if (coupon is null)
            return new ApplyCouponPreviewDto(false, "Cupom não encontrado.", subtotal.ToDto(), Money.Zero(subtotal.Currency).ToDto(), subtotal.ToDto());

        try
        {
            coupon.EnsureCanBeUsed(subtotal, _clock.UtcNow);
        }
        catch (InvalidCouponException ex)
        {
            return new ApplyCouponPreviewDto(false, ex.Message, subtotal.ToDto(), Money.Zero(subtotal.Currency).ToDto(), subtotal.ToDto());
        }

        var discount = coupon.CalculateDiscount(subtotal);
        var total = subtotal.Subtract(discount);
        if (total.IsNegative) total = Money.Zero(subtotal.Currency);

        return new ApplyCouponPreviewDto(true, null, subtotal.ToDto(), discount.ToDto(), total.ToDto());
    }
}
