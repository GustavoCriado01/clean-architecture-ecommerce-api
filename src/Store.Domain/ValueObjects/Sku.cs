using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.ValueObjects;

public sealed class Sku : ValueObject
{
    private static readonly Regex Pattern = new(
        @"^[A-Z0-9]+(-[A-Z0-9]+)*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Value { get; }

    public Sku(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("SKU é obrigatório.");

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length is < 3 or > 32)
            throw new DomainException("SKU deve ter entre 3 e 32 caracteres.");
        if (!Pattern.IsMatch(normalized))
            throw new DomainException("SKU contém caracteres inválidos.");

        Value = normalized;
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }
}
