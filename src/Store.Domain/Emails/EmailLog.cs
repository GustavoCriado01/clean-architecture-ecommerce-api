using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Emails;

/// <summary>
/// Registro de auditoria de cada e-mail solicitado. Criado em
/// <see cref="EmailStatus.Pending"/> no momento em que a aplicação enfileira o
/// envio e atualizado pelo worker (<c>SendEmailJob</c>) após chamar o provider.
/// Mantém apenas metadados — nunca o corpo renderizado nem dados sensíveis.
/// </summary>
public sealed class EmailLog : Entity
{
    public string TemplateKey { get; private set; } = null!;
    public string ToEmail { get; private set; } = null!;
    public string Subject { get; private set; } = string.Empty;
    public string Provider { get; private set; } = string.Empty;

    /// <summary>
    /// Modelo de placeholders serializado (JSON). Usado pelo worker para
    /// renderizar o template no momento do envio. Contém apenas os valores que
    /// já apareceriam no e-mail (nomes, números de pedido, códigos curtos).
    /// </summary>
    public string PayloadJson { get; private set; } = "{}";
    public EmailStatus Status { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }
    public DateTime? FailedAt { get; private set; }
    public int RetryCount { get; private set; }
    public string? CorrelationId { get; private set; }

    /// <summary>
    /// Chave de deduplicação (ADR-039): evita enviar o mesmo e-mail transacional
    /// duas vezes (ex.: <c>tipo:entidade</c>). Null quando não há dedup.
    /// </summary>
    public string? DedupeKey { get; private set; }

    private EmailLog() { }

    public EmailLog(
        string templateKey,
        string toEmail,
        string payloadJson,
        DateTime now,
        string? correlationId = null,
        string? dedupeKey = null)
    {
        if (string.IsNullOrWhiteSpace(templateKey)) throw new DomainException("TemplateKey é obrigatória.");
        if (string.IsNullOrWhiteSpace(toEmail)) throw new DomainException("Destinatário é obrigatório.");

        TemplateKey = templateKey.Trim();
        ToEmail = toEmail.Trim();
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        Status = EmailStatus.Pending;
        CreatedAt = now;
        RetryCount = 0;
        CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId.Trim();
        DedupeKey = string.IsNullOrWhiteSpace(dedupeKey) ? null : dedupeKey.Trim();
    }

    /// <summary>Registra o assunto e o provider resolvidos no momento do envio.</summary>
    public void Describe(string subject, string provider)
    {
        Subject = subject ?? string.Empty;
        Provider = provider ?? string.Empty;
    }

    public void MarkSent(string? providerMessageId, DateTime now)
    {
        Status = EmailStatus.Sent;
        ProviderMessageId = providerMessageId;
        SentAt = now;
        ErrorMessage = null;
    }

    public void MarkFailed(string? errorMessage, DateTime now)
    {
        Status = EmailStatus.Failed;
        FailedAt = now;
        ErrorMessage = Truncate(errorMessage, 2000);
    }

    /// <summary>
    /// Marca uma tentativa que falhou de forma transitória — o log permanece
    /// <see cref="EmailStatus.Pending"/> para que o Hangfire reprocesse.
    /// </summary>
    public void RegisterTransientFailure(string? errorMessage, DateTime now)
    {
        RetryCount++;
        FailedAt = now;
        ErrorMessage = Truncate(errorMessage, 2000);
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}
