using Store.Domain.Common;
using Store.Domain.Coupons;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

/// <summary>
/// Snapshot histórico do cupom aplicado ao pedido (ADR-037). Preserva a regra
/// (tipo/valor) e o desconto efetivamente aplicado, mesmo que o cupom seja
/// editado/desativado depois. O total do pedido nunca é recalculado pela regra atual.
/// </summary>
public sealed class CouponSnapshot : ValueObject
{
    public string Code { get; }
    public CouponType Type { get; }
    public decimal Value { get; }
    public string? Description { get; }
    public Money DiscountAmount { get; }

    private CouponSnapshot() { Code = null!; DiscountAmount = null!; }

    public CouponSnapshot(string code, CouponType type, decimal value, string? description, Money discountAmount)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("Código do cupom é obrigatório.");
        if (discountAmount is null) throw new DomainException("Desconto aplicado é obrigatório.");

        Code = code.Trim();
        Type = type;
        Value = value;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        DiscountAmount = discountAmount;
    }

    public static CouponSnapshot From(Coupon coupon, Money discountAmount)
    {
        if (coupon is null) throw new DomainException("Cupom é obrigatório.");
        return new CouponSnapshot(coupon.Code, coupon.Type, coupon.Value, coupon.Description, discountAmount);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Code;
        yield return Type;
        yield return Value;
        yield return Description;
        yield return DiscountAmount;
    }
}
