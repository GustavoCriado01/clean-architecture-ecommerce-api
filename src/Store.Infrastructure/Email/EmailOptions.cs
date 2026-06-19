using Microsoft.Extensions.Options;

namespace Store.Infrastructure.Email;

/// <summary>
/// Configuração de e-mail lida via Options Pattern (seção <c>Email</c>).
/// Em Dev, basta <c>Provider = Fake</c>. Em produção, <c>Provider = Resend</c>
/// exige <see cref="EmailResendOptions.ApiKey"/>, <see cref="FromEmail"/> e
/// <see cref="FromName"/> — validado no startup (<c>ValidateOnStart</c>).
///
/// A API Key NUNCA deve ser versionada: use variável de ambiente
/// <c>Email__Resend__ApiKey</c> ou user-secrets.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public const string FakeProvider = "Fake";
    public const string ResendProvider = "Resend";

    public string Provider { get; set; } = FakeProvider; // "Fake" | "Resend"
    public string FromEmail { get; set; } = "noreply@store.local";
    public string FromName { get; set; } = "Store";

    /// <summary>Destinatário das notificações administrativas (jobs/vendas).</summary>
    public string? AdminAddress { get; set; }

    public EmailResendOptions Resend { get; set; } = new();

    public bool IsResend =>
        string.Equals(Provider, ResendProvider, StringComparison.OrdinalIgnoreCase);
}

public sealed class EmailResendOptions
{
    public string? ApiKey { get; set; }
    public string BaseUrl { get; set; } = "https://api.resend.com";
}

/// <summary>
/// Valida <see cref="EmailOptions"/> no startup. Quando o provider é Resend,
/// ApiKey, FromEmail e FromName são obrigatórios — falha o boot se faltarem,
/// evitando subir uma API que silenciosamente não envia e-mail.
/// </summary>
internal sealed class EmailOptionsValidator : IValidateOptions<EmailOptions>
{
    public ValidateOptionsResult Validate(string? name, EmailOptions options)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Provider))
            errors.Add("Email:Provider é obrigatório (Fake | Resend).");

        if (options.IsResend)
        {
            if (string.IsNullOrWhiteSpace(options.Resend.ApiKey))
                errors.Add("Email:Resend:ApiKey é obrigatória quando Provider=Resend. Configure via variável de ambiente Email__Resend__ApiKey.");
            if (string.IsNullOrWhiteSpace(options.FromEmail))
                errors.Add("Email:FromEmail é obrigatório quando Provider=Resend.");
            if (string.IsNullOrWhiteSpace(options.FromName))
                errors.Add("Email:FromName é obrigatório quando Provider=Resend.");
            if (string.IsNullOrWhiteSpace(options.Resend.BaseUrl))
                errors.Add("Email:Resend:BaseUrl é obrigatório quando Provider=Resend.");
        }

        return errors.Count > 0
            ? ValidateOptionsResult.Fail(errors)
            : ValidateOptionsResult.Success;
    }
}
