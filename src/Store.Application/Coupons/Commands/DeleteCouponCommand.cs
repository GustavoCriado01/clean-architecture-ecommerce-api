using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Coupons;

namespace Store.Application.Coupons.Commands;

/// <summary>
/// Delete lógico de cupom (ADR-038). Impede aplicação em novos carrinhos/checkouts;
/// pedidos antigos mantêm o snapshot do cupom. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record DeleteCouponCommand(Guid CouponId, string? Reason = null) : ICommand;

internal sealed class DeleteCouponCommandValidator : AbstractValidator<DeleteCouponCommand>
{
    public DeleteCouponCommandValidator()
    {
        RuleFor(x => x.CouponId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class DeleteCouponCommandHandler : ICommandHandler<DeleteCouponCommand>
{
    private readonly ICouponRepository _coupons;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<DeleteCouponCommand> _validator;

    public DeleteCouponCommandHandler(
        ICouponRepository coupons,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<DeleteCouponCommand> validator)
    {
        _coupons = coupons;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(DeleteCouponCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var coupon = await _coupons.GetByIdAsync(command.CouponId, cancellationToken)
            ?? throw new NotFoundException(nameof(Coupon), command.CouponId);

        coupon.SoftDelete(adminId, command.Reason, _clock.UtcNow);
        _coupons.Update(coupon);

        await _audit.LogAsync(
            AdminAuditAction.CouponSoftDeleted,
            AuditedEntityType.Coupon,
            coupon.Id.ToString(),
            coupon.Code,
            $"Cupom \"{coupon.Code}\" removido logicamente.",
            before: new { coupon.Code, coupon.IsActive },
            metadata: command.Reason is null ? null : new { reason = command.Reason },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
