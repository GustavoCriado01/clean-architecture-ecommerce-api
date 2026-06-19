using System.Text.RegularExpressions;

namespace Store.Infrastructure.Observability;

/// <summary>
/// Sanitização de dados para logs (ADR-049). Regra de ouro: logar IDs/refs, não dados
/// pessoais nem segredos. Quando um valor sensível precisar aparecer (ex.: e-mail para
/// suporte), mascarar. Mensagens de exceção são reduzidas a um texto curto sem PII.
/// </summary>
public static partial class LogSanitizer
{
    /// <summary>Mascara e-mail: <c>maria@dominio.com</c> → <c>m***@dominio.com</c>.</summary>
    public static string? MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return email;
        var at = email.IndexOf('@');
        if (at <= 0) return "***";
        var first = email[0];
        var domain = email[(at + 1)..];
        return $"{first}***@{domain}";
    }

    /// <summary>Mascara documento mantendo só os 2 últimos dígitos.</summary>
    public static string? MaskDocument(string? document)
    {
        if (string.IsNullOrWhiteSpace(document)) return document;
        var digits = DigitsRegex().Replace(document, "");
        if (digits.Length <= 2) return "***";
        return $"***{digits[^2..]}";
    }

    /// <summary>
    /// Texto curto e seguro para a mensagem da exceção (sem stack trace, sem PII óbvia).
    /// Usa a base exception e corta o tamanho. Não substitui o log da exceção em si
    /// (que o Serilog grava no campo dedicado <c>@x</c>).
    /// </summary>
    public static string SanitizeException(Exception exception, int maxLength = 300)
    {
        var message = exception.GetBaseException().Message ?? string.Empty;
        message = NewLinesRegex().Replace(message, " ").Trim();
        return message.Length <= maxLength ? message : message[..maxLength] + "…";
    }

    [GeneratedRegex(@"\D")]
    private static partial Regex DigitsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex NewLinesRegex();
}
