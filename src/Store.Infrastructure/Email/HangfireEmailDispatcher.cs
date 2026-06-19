using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Emails;

namespace Store.Infrastructure.Email;

/// <summary>
/// Implementação de <see cref="IEmailDispatcher"/>: grava um
/// <see cref="EmailLog"/> Pending e enfileira o <see cref="SendEmailJob"/> na
/// fila <c>emails</c> do Hangfire. O request HTTP retorna sem esperar o envio.
/// </summary>
internal sealed class HangfireEmailDispatcher : IEmailDispatcher
{
    private readonly IEmailLogRepository _logs;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IBackgroundJobClient _jobs;
    private readonly ILogger<HangfireEmailDispatcher> _logger;

    public HangfireEmailDispatcher(
        IEmailLogRepository logs,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IBackgroundJobClient jobs,
        ILogger<HangfireEmailDispatcher> logger)
    {
        _logs = logs;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _jobs = jobs;
        _logger = logger;
    }

    public async Task<Guid> EnqueueAsync(
        string templateKey,
        string to,
        IDictionary<string, string> model,
        string? correlationId,
        CancellationToken cancellationToken,
        string? dedupeKey = null)
    {
        // Dedup (ADR-039): se já há um e-mail ativo (Pending/Sent) com a mesma chave,
        // não reenvia — evita duplicidade de e-mail transacional/operacional.
        if (!string.IsNullOrWhiteSpace(dedupeKey)
            && await _logs.ExistsActiveByDedupeKeyAsync(dedupeKey, cancellationToken))
        {
            _logger.LogInformation(
                "E-mail deduplicado (ignorado): template={Template} to={To} dedupeKey={DedupeKey}.",
                templateKey, to, dedupeKey);
            return Guid.Empty;
        }

        var payloadJson = JsonSerializer.Serialize(model);
        var log = new EmailLog(templateKey, to, payloadJson, _clock.UtcNow, correlationId, dedupeKey);

        _logs.Add(log);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Enfileira só depois do commit, garantindo que o worker encontre o log.
        _jobs.Enqueue<SendEmailJob>(job => job.SendEmailAsync(log.Id, null!, CancellationToken.None));

        _logger.LogInformation(
            "E-mail enfileirado: template={Template} to={To} logId={LogId}.",
            templateKey, to, log.Id);

        return log.Id;
    }
}
