namespace Store.Application.Payments;

/// <summary>
/// Whitelist fechada de métodos de pagamento aceitos. O backend rejeita qualquer
/// valor fora desta lista no <c>CreatePaymentCommand</c>; o frontend espelha o
/// catálogo em <c>features/payments/methodCatalog.ts</c>.
/// </summary>
public static class PaymentMethodCatalog
{
    public const string Pix = "Pix";
    public const string Boleto = "Boleto";
    public const string CreditCard = "CreditCard";
    public const string PayPal = "PayPal";
    public const string PicPay = "PicPay";

    public static readonly IReadOnlySet<string> Allowed =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Pix,
            Boleto,
            CreditCard,
            PayPal,
            PicPay,
        };

    public static bool IsValid(string? method) =>
        !string.IsNullOrWhiteSpace(method) && Allowed.Contains(method);
}
