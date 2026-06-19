namespace Store.Application.PaymentMethods.Dtos;

/// <summary>
/// DTO de saída — <b>nunca</b> contém <c>AliasToken</c>, <c>cardNumber</c> ou
/// <c>cvv</c>. Apenas metadados não sensíveis para a UI identificar o cartão
/// (ver ADR-020).
/// </summary>
public sealed record SavedPaymentMethodDto(
    Guid Id,
    string Brand,
    string CardholderName,
    string Last4,
    int ExpirationMonth,
    int ExpirationYear,
    bool IsDefault,
    DateTime CreatedAt);
