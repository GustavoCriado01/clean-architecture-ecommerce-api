using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.ValueObjects;

public sealed class Email : ValueObject
{
    private static readonly Regex Pattern = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Value { get; }

    public Email(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("E-mail é obrigatório.");

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.Length > 254)
            throw new DomainException("E-mail excede 254 caracteres.");
        if (!Pattern.IsMatch(normalized))
            throw new DomainException("E-mail inválido.");

        Value = normalized;
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }
}
