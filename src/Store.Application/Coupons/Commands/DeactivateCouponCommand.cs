using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Coupons;

namespace Store.Application.Coupons.Commands;

public sealed record DeactivateCouponCommand(Guid CouponId) : ICommand;

internal sealed class DeactivateCouponCommandValidator : AbstractValidator<DeactivateCouponCommand>
{
    public DeactivateCouponCommandValidator() => RuleFor(x => x.CouponId).NotEmpty();
}

internal sealed class DeactivateCouponCommandHandler : ICommandHandler<DeactivateCouponCommand>
{
    private readonly ICouponRepository _coupons;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeactivateCouponCommand> _validator;

    public DeactivateCouponCommandHandler(
        ICouponRepository coupons,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<DeactivateCouponCommand> validator)
    {
        _coupons = coupons;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeactivateCouponCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var coupon = await _coupons.GetByIdAsync(command.CouponId, cancellationToken)
            ?? throw new NotFoundException(nameof(Coupon), command.CouponId);

        if (!coupon.IsActive) return; // idempotente
        coupon.Deactivate();
        _coupons.Update(coupon);

        await _audit.LogAsync(
            AdminAuditAction.CouponDeactivated,
            AuditedEntityType.Coupon,
            coupon.Id.ToString(),
            coupon.Code,
            $"Cupom \"{coupon.Code}\" desativado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
