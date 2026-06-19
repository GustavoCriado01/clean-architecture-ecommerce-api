using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Payments;

/// <summary>
/// Cartão salvo do cliente para reuso em compras futuras.
///
/// <b>NUNCA</b> contém PAN, CVV ou qualquer dado sensível real de cartão.
/// Persistimos apenas metadados não sensíveis + um <c>AliasToken</c> opaco
/// gerado pelo <c>IPaymentMethodVault</c> (ver ADR-020). Em produção real,
/// o <c>AliasToken</c> é substituído pelo token emitido pelo PSP — sem mudar
/// domínio ou frontend.
/// </summary>
public sealed class SavedPaymentMethod : AggregateRoot
{
    public Guid CustomerId { get; private set; }
    public string Brand { get; private set; } = null!;
    public string CardholderName { get; private set; } = null!;

    /// <summary>Token opaco do vault. Nunca exposto via HTTP.</summary>
    public string AliasToken { get; private set; } = null!;

    /// <summary>Últimos 4 dígitos do cartão — exibido na UI para identificação.</summary>
    public string Last4Digits { get; private set; } = null!;

    public int ExpirationMonth { get; private set; }
    public int ExpirationYear { get; private set; }
    public bool IsDefault { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private SavedPaymentMethod() { }

    public SavedPaymentMethod(
        Guid customerId,
        string brand,
        string cardholderName,
        string aliasToken,
        string last4Digits,
        int expirationMonth,
        int expirationYear,
        bool isDefault,
        DateTime? now = null)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("CustomerId é obrigatório.");
        if (string.IsNullOrWhiteSpace(brand))
            throw new DomainException("Brand é obrigatório.");
        if (string.IsNullOrWhiteSpace(cardholderName))
            throw new DomainException("CardholderName é obrigatório.");
        if (string.IsNullOrWhiteSpace(aliasToken))
            throw new DomainException("AliasToken é obrigatório.");
        if (last4Digits is null || last4Digits.Length != 4 || !last4Digits.All(char.IsDigit))
            throw new DomainException("Last4Digits deve conter exatamente 4 dígitos.");
        if (expirationMonth is < 1 or > 12)
            throw new DomainException("Mês de expiração inválido (1–12).");
        var currentYear = (now ?? DateTime.UtcNow).Year;
        if (expirationYear < currentYear || expirationYear > currentYear + 30)
            throw new DomainException("Ano de expiração inválido.");

        CustomerId = customerId;
        Brand = brand;
        CardholderName = cardholderName.Trim();
        AliasToken = aliasToken;
        Last4Digits = last4Digits;
        ExpirationMonth = expirationMonth;
        ExpirationYear = expirationYear;
        IsDefault = isDefault;
        CreatedAt = now ?? DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void MarkAsDefault(DateTime? now = null)
    {
        if (IsDefault) return;
        IsDefault = true;
        UpdatedAt = now ?? DateTime.UtcNow;
    }

    public void UnmarkDefault(DateTime? now = null)
    {
        if (!IsDefault) return;
        IsDefault = false;
        UpdatedAt = now ?? DateTime.UtcNow;
    }

    public void UpdateExpiration(int month, int year, DateTime? now = null)
    {
        if (month is < 1 or > 12)
            throw new DomainException("Mês de expiração inválido (1–12).");
        var currentYear = (now ?? DateTime.UtcNow).Year;
        if (year < currentYear || year > currentYear + 30)
            throw new DomainException("Ano de expiração inválido.");

        ExpirationMonth = month;
        ExpirationYear = year;
        UpdatedAt = now ?? DateTime.UtcNow;
    }

    public bool IsExpired(DateTime? now = null)
    {
        var current = now ?? DateTime.UtcNow;
        if (ExpirationYear < current.Year) return true;
        if (ExpirationYear == current.Year && ExpirationMonth < current.Month) return true;
        return false;
    }
}
