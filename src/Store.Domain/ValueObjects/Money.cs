using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.ValueObjects;

public sealed class Money : ValueObject
{
    public const string DefaultCurrency = "BRL";

    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency = DefaultCurrency)
    {
        if (string.IsNullOrWhiteSpace(currency))
            throw new DomainException("Moeda é obrigatória.");
        var normalized = currency.Trim();
        if (normalized.Length != 3)
            throw new DomainException("Moeda deve ter 3 letras (ISO 4217).");

        Amount = amount;
        Currency = normalized.ToUpperInvariant();
    }

    public static Money Zero(string currency = DefaultCurrency) => new(0m, currency);

    public bool IsNegative => Amount < 0m;
    public bool IsZero => Amount == 0m;
    public bool IsPositive => Amount > 0m;

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Multiply(int factor) => new(Amount * factor, Currency);

    public static bool operator >(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount > right.Amount;
    }

    public static bool operator <(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount < right.Amount;
    }

    public static bool operator >=(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount >= right.Amount;
    }

    public static bool operator <=(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount <= right.Amount;
    }

    private void EnsureSameCurrency(Money other)
    {
        if (other is null) throw new DomainException("Valor monetário é obrigatório.");
        if (Currency != other.Currency)
            throw new DomainException($"Moedas incompatíveis: {Currency} e {other.Currency}.");
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    public override string ToString() => $"{Amount:0.00} {Currency}";
}
