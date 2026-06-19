using Hangfire;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.FeatureFlags;
using Store.Application.Finance;
using Store.Application.Observability;
using Store.Domain.Finance;

namespace Store.Worker.Jobs;

/// <summary>
/// Fechamento financeiro do dia anterior (ADR-042). DESABILITADO por padrão
/// (<c>FinancialReconciliation:DailyJob:Enabled=false</c>); a execução principal da v1 é
/// manual pela tela do Admin. Idempotente: não refaz o fechamento de um período já coberto.
/// </summary>
public sealed class FinancialReconciliationDailyJob
{
    private readonly IFinancialReconciliationService _service;
    private readonly IFinancialReconciliationRepository _repo;
    private readonly IFeatureFlagService _featureFlags;
    private readonly IDateTimeProvider _clock;
    private readonly FinancialReconciliationOptions _options;
    private readonly ILogger<FinancialReconciliationDailyJob> _logger;

    public FinancialReconciliationDailyJob(
        IFinancialReconciliationService service,
        IFinancialReconciliationRepository repo,
        IFeatureFlagService featureFlags,
        IDateTimeProvider clock,
        IOptions<FinancialReconciliationOptions> options,
        ILogger<FinancialReconciliationDailyJob> logger)
    {
        _service = service;
        _repo = repo;
        _featureFlags = featureFlags;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Kill switch operacional do job (ADR-046/048) + flag de config (ambos default OFF).
        if (!_options.DailyJob.Enabled
            || !await _featureFlags.IsEnabledAsync(FeatureFlagKeys.Jobs.FinancialReconciliationDailyEnabled, cancellationToken))
        {
            _logger.LogEvent(LogEvents.JobSkippedByFlag, "Job de reconciliação diária desabilitado (config/flag).",
                LogFields.FlagKey, FeatureFlagKeys.Jobs.FinancialReconciliationDailyEnabled, LogLevel.Debug);
            return;
        }

        var provider = string.IsNullOrWhiteSpace(_options.DailyJob.Provider)
            ? _options.DefaultProvider : _options.DailyJob.Provider;

        // Fechamento do DIA ANTERIOR (UTC), [00:00, 24:00).
        var today = _clock.UtcNow.Date;
        var periodStart = today.AddDays(-1);
        var periodEnd = today;

        if (await _repo.ExistsRunForPeriodAsync(provider, periodStart, periodEnd, cancellationToken))
        {
            _logger.LogInformation(
                "Reconciliação diária já existe para {Provider} {Start:yyyy-MM-dd} — pulando.", provider, periodStart);
            return;
        }

        var runId = await _service.RunAsync(
            provider, periodStart, periodEnd, FinancialReconciliationTrigger.Scheduled, null, cancellationToken);
        _logger.LogInformation(
            "Reconciliação diária {RunId} criada ({Provider}, {Start:yyyy-MM-dd}).", runId, provider, periodStart);
    }
}
