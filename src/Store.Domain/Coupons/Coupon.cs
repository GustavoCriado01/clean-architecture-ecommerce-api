using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Coupons;

public sealed class Coupon : AggregateRoot
{
    public string Code { get; private set; } = null!;
    public CouponType Type { get; private set; }
    public decimal Value { get; private set; }
    public Money? MinOrderAmount { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public int? MaxUses { get; private set; }
    public int CurrentUses { get; private set; }
    public bool IsActive { get; private set; }

    private Coupon() { }

    public Coupon(
        string code,
        CouponType type,
        decimal value,
        Money? minOrderAmount = null,
        DateTime? expiresAt = null,
        int? maxUses = null)
    {
        SetCode(code);

        if (type == CouponType.Percentage)
        {
            if (value < 0 || value > 100)
                throw new DomainException("Cupom percentual deve estar entre 0 e 100.");
        }
        else
        {
            if (value <= 0)
                throw new DomainException("Cupom de valor fixo deve ser maior que zero.");
        }

        if (maxUses is not null && maxUses <= 0)
            throw new DomainException("Uso máximo deve ser maior que zero.");

        Type = type;
        Value = value;
        MinOrderAmount = minOrderAmount;
        ExpiresAt = expiresAt;
        MaxUses = maxUses;
        CurrentUses = 0;
        IsActive = true;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;

    public bool CanBeUsed(Money subtotal, DateTime? now = null)
    {
        if (subtotal is null) return false;
        var current = now ?? DateTime.UtcNow;
        if (!IsActive) return false;
        if (ExpiresAt is not null && current > ExpiresAt) return false;
        if (MaxUses is not null && CurrentUses >= MaxUses) return false;
        if (MinOrderAmount is not null && subtotal < MinOrderAmount) return false;
        return true;
    }

    public void EnsureCanBeUsed(Money subtotal, DateTime? now = null)
    {
        if (subtotal is null) throw new DomainException("Subtotal é obrigatório.");
        var current = now ?? DateTime.UtcNow;

        if (!IsActive)
            throw new InvalidCouponException($"Cupom '{Code}' está inativo.");
        if (ExpiresAt is not null && current > ExpiresAt)
            throw new InvalidCouponException($"Cupom '{Code}' expirou.");
        if (MaxUses is not null && CurrentUses >= MaxUses)
            throw new InvalidCouponException($"Cupom '{Code}' atingiu o uso máximo.");
        if (MinOrderAmount is not null && subtotal < MinOrderAmount)
            throw new InvalidCouponException(
                $"Cupom '{Code}' exige valor mínimo de {MinOrderAmount}.");
    }

    public Money CalculateDiscount(Money subtotal)
    {
        if (subtotal is null) throw new DomainException("Subtotal é obrigatório.");

        var raw = Type == CouponType.Percentage
            ? new Money(
                Math.Round(subtotal.Amount * Value / 100m, 2, MidpointRounding.AwayFromZero),
                subtotal.Currency)
            : new Money(Value, subtotal.Currency);

        return raw > subtotal ? subtotal : raw;
    }

    public void Use(Money subtotal, DateTime? now = null)
    {
        EnsureCanBeUsed(subtotal, now);
        CurrentUses++;
    }

    private void SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Código do cupom é obrigatório.");
        var normalized = code.Trim().ToUpperInvariant();
        if (normalized.Length is < 3 or > 50)
            throw new DomainException("Código do cupom deve ter entre 3 e 50 caracteres.");
        Code = normalized;
    }
}
