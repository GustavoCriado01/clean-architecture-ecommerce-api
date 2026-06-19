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
/// Restaura um cupom removido logicamente (ADR-038). Bloqueia se o code já estiver
/// em uso por outro cupom ativo. Apenas Administrador (RBAC na API).
/// </summary>
public sealed record RestoreCouponCommand(Guid CouponId) : ICommand;

internal sealed class RestoreCouponCommandValidator : AbstractValidator<RestoreCouponCommand>
{
    public RestoreCouponCommandValidator()
    {
        RuleFor(x => x.CouponId).NotEmpty();
    }
}

internal sealed class RestoreCouponCommandHandler : ICommandHandler<RestoreCouponCommand>
{
    private readonly ICouponRepository _coupons;
    private readonly IAdminAuditContext _auditContext;
    private readonly IAdminAuditLogger _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<RestoreCouponCommand> _validator;

    public RestoreCouponCommandHandler(
        ICouponRepository coupons,
        IAdminAuditContext auditContext,
        IAdminAuditLogger audit,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        IValidator<RestoreCouponCommand> validator)
    {
        _coupons = coupons;
        _auditContext = auditContext;
        _audit = audit;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task HandleAsync(RestoreCouponCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var adminId = _auditContext.AdminUserId
            ?? throw new UnauthorizedAccessException("Ação restrita a administradores.");

        var coupon = await _coupons.GetByIdAsync(command.CouponId, cancellationToken)
            ?? throw new NotFoundException(nameof(Coupon), command.CouponId);

        // ExistsByCodeAsync ignora removidos: true apenas se OUTRO cupom ativo já
        // usa o code (ADR-038).
        if (await _coupons.ExistsByCodeAsync(coupon.Code, cancellationToken))
            throw new BusinessRuleException(
                $"Não é possível restaurar: o código \"{coupon.Code}\" já está em uso por outro cupom ativo.");

        coupon.Restore(adminId, _clock.UtcNow);
        _coupons.Update(coupon);

        await _audit.LogAsync(
            AdminAuditAction.CouponRestored,
            AuditedEntityType.Coupon,
            coupon.Id.ToString(),
            coupon.Code,
            $"Cupom \"{coupon.Code}\" restaurado.",
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
