using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Coupons;

namespace Store.Application.Coupons.Commands;

public sealed record ActivateCouponCommand(Guid CouponId) : ICommand;

internal sealed class ActivateCouponCommandValidator : AbstractValidator<ActivateCouponCommand>
{
    public ActivateCouponCommandValidator() => RuleFor(x => x.CouponId).NotEmpty();
}

internal sealed class ActivateCouponCommandHandler : ICommandHandler<ActivateCouponCommand>
{
    private readonly ICouponRepository _coupons;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<ActivateCouponCommand> _validator;

    public ActivateCouponCommandHandler(
        ICouponRepository coupons,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<ActivateCouponCommand> validator)
    {
        _coupons = coupons;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(ActivateCouponCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var coupon = await _coupons.GetByIdAsync(command.CouponId, cancellationToken)
            ?? throw new NotFoundException(nameof(Coupon), command.CouponId);

        if (coupon.IsActive) return; // idempotente
        coupon.Activate();
        _coupons.Update(coupon);

        await _audit.LogAsync(
            AdminAuditAction.CouponActivated,
            AuditedEntityType.Coupon,
            coupon.Id.ToString(),
            coupon.Code,
            $"Cupom \"{coupon.Code}\" ativado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
