using System.Text.Json;
using Hangfire;
using Hangfire.Server;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Email;

/// <summary>
/// Job Hangfire que processa um <see cref="Store.Domain.Emails.EmailLog"/>
/// Pending: carrega o template, renderiza com o payload salvo, chama o
/// <see cref="IEmailProvider"/> e atualiza o log (Sent/Failed).
///
/// Retry: falhas transitórias (5xx/rede) lançam exceção e o Hangfire
/// reprocessa (<see cref="MaxAttempts"/> tentativas). Falhas permanentes (4xx)
/// marcam o log como Failed sem reprocessar.
/// </summary>
public sealed class SendEmailJob
{
    public const int MaxAttempts = 5;

    private readonly IEmailLogRepository _logs;
    private readonly IEmailTemplateRepository _templates;
    private readonly IEmailTemplateRenderer _renderer;
    private readonly IHtmlEmailComposer _composer;
    private readonly IStoreBrandingProvider _branding;
    private readonly IEmailProvider _provider;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<SendEmailJob> _logger;

    public SendEmailJob(
        IEmailLogRepository logs,
        IEmailTemplateRepository templates,
        IEmailTemplateRenderer renderer,
        IHtmlEmailComposer composer,
        IStoreBrandingProvider branding,
        IEmailProvider provider,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        ILogger<SendEmailJob> logger)
    {
        _logs = logs;
        _templates = templates;
        _renderer = renderer;
        _composer = composer;
        _branding = branding;
        _provider = provider;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger;
    }

    [Queue("emails")]
    [AutomaticRetry(Attempts = MaxAttempts, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task SendEmailAsync(Guid emailLogId, PerformContext? context, CancellationToken cancellationToken)
    {
        var log = await _logs.GetByIdAsync(emailLogId, cancellationToken);
        if (log is null)
        {
            _logger.LogWarning("SendEmailJob: EmailLog {LogId} não encontrado.", emailLogId);
            return;
        }

        // Idempotência: se já foi enviado, não reenvia (ex: retry após sucesso parcial).
        if (log.Status == Store.Domain.Emails.EmailStatus.Sent)
            return;

        var template = await _templates.GetByKeyAsync(log.TemplateKey, cancellationToken);
        if (template is null || !template.IsActive)
        {
            log.Describe(string.Empty, _provider.Name);
            log.MarkFailed($"Template '{log.TemplateKey}' não encontrado ou inativo.", _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogWarning(
                "SendEmailJob: template {Template} ausente/inativo (log {LogId}).", log.TemplateKey, log.Id);
            return;
        }

        var model = DeserializeModel(log.PayloadJson);
        var subject = _renderer.Render(template.Subject, model);
        // Marca efetiva (admin + defaults de ambiente), resolvida no envio.
        var branding = await _branding.GetEffectiveAsync(cancellationToken);
        // HTML: conteúdo renderizado (com escaping) + layout mestre white-label.
        var html = _composer.Compose(template.HtmlBody, model, subject, branding);
        // Texto-plano: render simples + cabeçalho/rodapé de marca.
        var text = _composer.ComposeText(_renderer.Render(template.TextBody, model), branding);

        log.Describe(subject, _provider.Name);

        var result = await _provider.SendAsync(
            new EmailMessage(log.ToEmail, subject, html, text),
            cancellationToken);

        if (result.Success)
        {
            log.MarkSent(result.ProviderMessageId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        if (!result.IsTransient)
        {
            // 4xx — não adianta reprocessar.
            log.MarkFailed(result.ErrorMessage, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogWarning(
                "SendEmailJob: falha permanente no envio (log {LogId}).", log.Id);
            return;
        }

        // Transitório: registra a tentativa e decide entre reprocessar ou desistir.
        var attempt = context?.GetJobParameter<int>("RetryCount") ?? 0;
        log.RegisterTransientFailure(result.ErrorMessage, _clock.UtcNow);

        if (attempt >= MaxAttempts)
        {
            log.MarkFailed(result.ErrorMessage, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogError(
                "SendEmailJob: esgotou {Attempts} tentativas (log {LogId}).", MaxAttempts, log.Id);
            return;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        // Lança para o Hangfire reprocessar com backoff.
        throw new InvalidOperationException(
            $"Falha transitória ao enviar e-mail (log {log.Id}): {result.ErrorMessage}");
    }

    private static Dictionary<string, string> DeserializeModel(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(StringComparer.OrdinalIgnoreCase);
        var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        return parsed is null
            ? new(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(parsed, StringComparer.OrdinalIgnoreCase);
    }
}
