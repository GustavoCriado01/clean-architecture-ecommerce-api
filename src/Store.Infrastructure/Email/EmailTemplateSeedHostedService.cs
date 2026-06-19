using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Emails;

namespace Store.Infrastructure.Email;

/// <summary>
/// Seed idempotente de <c>email_templates</c> no startup:
/// <list type="bullet">
///   <item><b>Insere</b> templates faltantes.</item>
///   <item><b>Faz upgrade</b> dos templates white-label: quando o
///   <c>HtmlBody</c> atual ainda bate exatamente com o default legado
///   (texto puro), substitui pelo novo HTML responsivo. Edições do operador
///   (HtmlBody diferente do legado) são preservadas.</item>
/// </list>
/// Equivalente ao <c>AdminSeedHostedService</c> em posicionamento.
/// </summary>
internal sealed class EmailTemplateSeedHostedService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<EmailTemplateSeedHostedService> _logger;

    public EmailTemplateSeedHostedService(
        IServiceProvider services,
        ILogger<EmailTemplateSeedHostedService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IEmailTemplateRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var clock = scope.ServiceProvider.GetRequiredService<IDateTimeProvider>();

        var inserted = 0;
        var upgraded = 0;
        foreach (var item in EmailTemplateSeed.All)
        {
            var existing = await repo.GetByKeyAsync(item.Key, cancellationToken);

            if (existing is null)
            {
                repo.Add(new EmailTemplate(
                    key: item.Key,
                    name: item.Name,
                    subject: item.Subject,
                    htmlBody: item.HtmlBody,
                    textBody: item.TextBody,
                    now: clock.UtcNow));
                inserted++;
                continue;
            }

            // Upgrade seguro: aplica o conteúdo mais novo do seed quando o
            // template NÃO foi editado por um operador. Sinais de "intocado":
            //   (a) o corpo ainda é o default legado (pré-white-label), ou
            //   (b) nunca foi alterado após a criação (UpdatedAt == CreatedAt).
            // Edições do operador (que mudam UpdatedAt) são preservadas.
            var matchesLegacy = EmailTemplateSeed.LegacyHtmlBodies.TryGetValue(item.Key, out var legacy)
                && string.Equals(existing.HtmlBody, legacy, StringComparison.Ordinal);
            var neverEditedByOperator = existing.UpdatedAt == existing.CreatedAt;
            var contentChanged = !string.Equals(existing.HtmlBody, item.HtmlBody, StringComparison.Ordinal)
                || !string.Equals(existing.TextBody, item.TextBody, StringComparison.Ordinal)
                || !string.Equals(existing.Subject, item.Subject, StringComparison.Ordinal);

            if (contentChanged && (matchesLegacy || neverEditedByOperator))
            {
                existing.Update(item.Subject, item.HtmlBody, item.TextBody, clock.UtcNow);
                repo.Update(existing);
                upgraded++;
            }
        }

        if (inserted > 0 || upgraded > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Email template seed: {Inserted} inseridos, {Upgraded} atualizados (white-label).",
                inserted, upgraded);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
