using System.Text.RegularExpressions;

namespace Store.Domain.Payments;

/// <summary>
/// Helpers para identificar a bandeira de um cartão a partir do PAN.
/// O PAN é usado APENAS para esta classificação e em seguida descartado pelo
/// vault — não chega ao domínio nem ao banco (ver ADR-020).
/// </summary>
public static class CardBrand
{
    public const string Visa = "Visa";
    public const string Mastercard = "Mastercard";
    public const string Elo = "Elo";
    public const string Amex = "Amex";
    public const string Hiper = "Hiper";
    public const string Unknown = "Unknown";

    // Padrões aproximados — suficientes para identificação visual do MVP.
    // Em produção real o PSP retorna o brand junto com o token.
    private static readonly Regex VisaRegex = new(@"^4\d{12}(\d{3}){0,2}$", RegexOptions.Compiled);
    private static readonly Regex MastercardRegex =
        new(@"^(5[1-5]\d{14}|2(2[2-9]\d|[3-6]\d{2}|7[01]\d|720)\d{12})$", RegexOptions.Compiled);
    private static readonly Regex AmexRegex = new(@"^3[47]\d{13}$", RegexOptions.Compiled);
    private static readonly Regex EloRegex =
        new(@"^(4011(78|79)|43(1274|8935)|45(1416|7393|763[12])|50(4175|6699|67[0-7]\d|9\d{3})|627780|636297|636368)\d{10}$",
            RegexOptions.Compiled);
    private static readonly Regex HiperRegex =
        new(@"^(637095|637568|637599|637609|637612)\d{10}$", RegexOptions.Compiled);

    public static string Detect(string cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber))
            return Unknown;

        var digits = new string(cardNumber.Where(char.IsDigit).ToArray());

        if (VisaRegex.IsMatch(digits)) return Visa;
        if (MastercardRegex.IsMatch(digits)) return Mastercard;
        if (AmexRegex.IsMatch(digits)) return Amex;
        if (EloRegex.IsMatch(digits)) return Elo;
        if (HiperRegex.IsMatch(digits)) return Hiper;

        return Unknown;
    }

    /// <summary>
    /// Validação Luhn (mod-10). Aplicada cedo, antes do vault, para falhar rápido.
    /// </summary>
    public static bool PassesLuhn(string cardNumber)
    {
        if (string.IsNullOrWhiteSpace(cardNumber)) return false;
        var digits = cardNumber.Where(char.IsDigit).Select(c => c - '0').ToArray();
        if (digits.Length < 12 || digits.Length > 19) return false;

        var sum = 0;
        var alt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i];
            if (alt)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
            alt = !alt;
        }
        return sum % 10 == 0;
    }
}
