using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Email;

/// <summary>
/// Provider de desenvolvimento. Não envia e-mail real: loga um preview seguro
/// (destinatário, assunto, tamanho do corpo) e devolve sucesso com um
/// ProviderMessageId fake. Default em Development.
/// </summary>
internal sealed class FakeEmailProvider : IEmailProvider
{
    private readonly EmailOptions _options;
    private readonly ILogger<FakeEmailProvider> _logger;

    public FakeEmailProvider(IOptions<EmailOptions> options, ILogger<FakeEmailProvider> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public string Name => EmailOptions.FakeProvider;

    public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        // Preview seguro: não logamos o HTML inteiro (pode conter dados do
        // cliente / códigos). Apenas metadados e um trecho curto do texto.
        var preview = message.Text is { Length: > 0 }
            ? message.Text[..Math.Min(80, message.Text.Length)].ReplaceLineEndings(" ")
            : "(sem corpo texto)";

        _logger.LogInformation(
            "[FakeEmailProvider] To={To} From={FromName} <{FromEmail}> Subject=\"{Subject}\" HtmlLen={HtmlLen} Preview=\"{Preview}\"",
            message.To,
            _options.FromName,
            _options.FromEmail,
            message.Subject,
            message.Html?.Length ?? 0,
            preview);

        var fakeId = $"fake-{Guid.NewGuid():N}";
        return Task.FromResult(EmailSendResult.Ok(fakeId));
    }
}
