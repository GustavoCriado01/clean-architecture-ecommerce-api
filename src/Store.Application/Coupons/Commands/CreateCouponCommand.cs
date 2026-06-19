using FluentValidation;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Auditing;
using Store.Domain.Coupons;
using Store.Domain.ValueObjects;

namespace Store.Application.Coupons.Commands;

public sealed record CreateCouponCommand(
    string Code,
    CouponType Type,
    decimal Value,
    string? Description = null,
    decimal? MinOrderAmount = null,
    string? Currency = "BRL",
    DateTime? StartsAt = null,
    DateTime? ExpiresAt = null,
    int? MaxUses = null) : ICommand<Guid>;

internal sealed class CreateCouponCommandValidator : AbstractValidator<CreateCouponCommand>
{
    public CreateCouponCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Matches(@"^[A-Z0-9_-]{3,50}$")
            .WithMessage("Código deve ter 3 a 50 caracteres maiúsculos / dígitos / _-.");
        RuleFor(x => x.Type).IsInEnum();
        // Validações fortes de valor (ADR-044) — espelham as invariantes do domínio.
        RuleFor(x => x.Value)
            .InclusiveBetween(1, 100)
            .When(x => x.Type == CouponType.Percentage)
            .WithMessage("Cupom percentual deve estar entre 1 e 100.");
        RuleFor(x => x.Value)
            .GreaterThan(0)
            .When(x => x.Type != CouponType.Percentage)
            .WithMessage("Cupom de valor fixo deve ser maior que zero.");
        RuleFor(x => x.MaxUses).GreaterThan(0).When(x => x.MaxUses is not null);
        RuleFor(x => x.MinOrderAmount).GreaterThan(0).When(x => x.MinOrderAmount is not null);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

internal sealed class CreateCouponCommandHandler : ICommandHandler<CreateCouponCommand, Guid>
{
    private readonly ICouponRepository _coupons;
    private readonly IAdminAuditLogger _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<CreateCouponCommand> _validator;

    public CreateCouponCommandHandler(
        ICouponRepository coupons,
        IAdminAuditLogger audit,
        IUnitOfWork unitOfWork,
        IValidator<CreateCouponCommand> validator)
    {
        _coupons = coupons;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Guid> HandleAsync(CreateCouponCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var normalized = command.Code.Trim().ToUpperInvariant();
        if (await _coupons.ExistsByCodeAsync(normalized, cancellationToken))
            throw new ValidationException($"Já existe cupom com o código '{normalized}'.");

        Money? minOrder = command.MinOrderAmount is null
            ? null
            : new Money(command.MinOrderAmount.Value, command.Currency ?? "BRL");

        var coupon = new Coupon(
            normalized,
            command.Type,
            command.Value,
            minOrder,
            command.ExpiresAt,
            command.MaxUses,
            command.Description,
            command.StartsAt);
        _coupons.Add(coupon);

        await _audit.LogAsync(
            AdminAuditAction.CouponCreated,
            AuditedEntityType.Coupon,
            coupon.Id.ToString(),
            coupon.Code,
            $"Cupom \"{coupon.Code}\" criado.",
            after: new { coupon.Code, command.Type, command.Value, command.MaxUses, command.ExpiresAt },
            cancellationToken: cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return coupon.Id;
    }
}
