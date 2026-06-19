using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Coupons;

public sealed class Coupon : AggregateRoot, ISoftDeletable
{
    public string Code { get; private set; } = null!;
    public string? Description { get; private set; }
    public CouponType Type { get; private set; }
    public decimal Value { get; private set; }
    public Money? MinOrderAmount { get; private set; }
    public DateTime? StartsAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public int? MaxUses { get; private set; }
    public int CurrentUses { get; private set; }
    public bool IsActive { get; private set; }

    // Delete lógico (ADR-038): distinto de IsActive (pausar). Cupom removido não
    // pode ser aplicado; pedidos antigos mantêm o snapshot do cupom.
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByAdminUserId { get; private set; }
    public string? DeleteReason { get; private set; }

    private Coupon() { }

    public Coupon(
        string code,
        CouponType type,
        decimal value,
        Money? minOrderAmount = null,
        DateTime? expiresAt = null,
        int? maxUses = null,
        string? description = null,
        DateTime? startsAt = null)
    {
        SetCode(code);

        if (type == CouponType.Percentage)
        {
            // v1 (ADR-044): percentual deve estar entre 1 e 100. Zero não desconta nada
            // (cupom inútil) e provavelmente é erro humano — bloqueamos.
            if (value < 1 || value > 100)
                throw new DomainException("Cupom percentual deve estar entre 1 e 100.");
        }
        else
        {
            if (value <= 0)
                throw new DomainException("Cupom de valor fixo deve ser maior que zero.");
        }

        if (maxUses is not null && maxUses <= 0)
            throw new DomainException("Uso máximo deve ser maior que zero.");

        if (startsAt is not null && expiresAt is not null && startsAt >= expiresAt)
            throw new DomainException("Data inicial deve ser anterior à data de expiração.");

        Type = type;
        Value = value;
        MinOrderAmount = minOrderAmount;
        StartsAt = startsAt;
        ExpiresAt = expiresAt;
        MaxUses = maxUses;
        CurrentUses = 0;
        IsActive = true;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void Activate()
    {
        if (IsDeleted) throw new DomainException("Cupom removido não pode ser ativado. Restaure-o primeiro.");
        IsActive = true;
    }

    public void Deactivate() => IsActive = false;

    /// <summary>Delete lógico (ADR-038).</summary>
    public void SoftDelete(Guid adminUserId, string? reason, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para remover.");
        if (IsDeleted) throw new DomainException("Cupom já está removido.");

        IsDeleted = true;
        DeletedAt = now;
        DeletedByAdminUserId = adminUserId;
        DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>
    /// Restaura um cupom removido. O conflito de Code com outro cupom ativo é
    /// validado na camada de aplicação antes de chamar.
    /// </summary>
    public void Restore(Guid adminUserId, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para restaurar.");
        if (!IsDeleted) throw new DomainException("Cupom não está removido.");

        IsDeleted = false;
        DeletedAt = null;
        DeletedByAdminUserId = null;
        DeleteReason = null;
    }

    public bool CanBeUsed(Money subtotal, DateTime? now = null)
    {
        if (subtotal is null) return false;
        var current = now ?? DateTime.UtcNow;
        if (IsDeleted) return false;
        if (!IsActive) return false;
        if (StartsAt is not null && current < StartsAt) return false;
        if (ExpiresAt is not null && current > ExpiresAt) return false;
        if (MaxUses is not null && CurrentUses >= MaxUses) return false;
        if (MinOrderAmount is not null && subtotal < MinOrderAmount) return false;
        return true;
    }

    public void EnsureCanBeUsed(Money subtotal, DateTime? now = null)
    {
        if (subtotal is null) throw new DomainException("Subtotal é obrigatório.");
        var current = now ?? DateTime.UtcNow;

        if (IsDeleted)
            throw new InvalidCouponException($"Cupom '{Code}' não está mais disponível.");
        if (!IsActive)
            throw new InvalidCouponException($"Cupom '{Code}' está inativo.");
        if (StartsAt is not null && current < StartsAt)
            throw new InvalidCouponException($"Cupom '{Code}' ainda não está válido.");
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
