namespace Store.Application.Abstractions.Services;

/// <summary>
/// Mensagem já renderizada, pronta para envio. O <c>From</c> não vem aqui —
/// é responsabilidade do provider, que o lê das opções de configuração.
/// </summary>
public sealed record EmailMessage(string To, string Subject, string Html, string? Text);

/// <summary>
/// Resultado de uma tentativa de envio pelo provider.
/// <paramref name="IsTransient"/> indica se vale a pena reprocessar (5xx/rede);
/// falhas 4xx devem vir com <c>IsTransient = false</c>.
/// </summary>
public sealed record EmailSendResult(
    bool Success,
    string? ProviderMessageId,
    string? ErrorMessage,
    bool IsTransient)
{
    public static EmailSendResult Ok(string? providerMessageId) =>
        new(true, providerMessageId, null, false);

    public static EmailSendResult Permanent(string? error) =>
        new(false, null, error, IsTransient: false);

    public static EmailSendResult Transient(string? error) =>
        new(false, null, error, IsTransient: true);
}

/// <summary>
/// Backend concreto de envio de e-mail (Fake em Dev, Resend em produção).
/// Recebe a mensagem já renderizada e devolve o resultado. Não resolve
/// templates nem grava logs — isso é orquestrado pelo <c>SendEmailJob</c>.
/// </summary>
public interface IEmailProvider
{
    /// <summary>Nome do provider para auditoria (ex: "Fake", "Resend").</summary>
    string Name { get; }

    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
