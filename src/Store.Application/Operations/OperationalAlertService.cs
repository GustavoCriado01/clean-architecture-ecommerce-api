using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Operations;

namespace Store.Application.Operations;

internal sealed class OperationalAlertService : IOperationalAlertService
{
    private readonly IOperationalAlertRepository _alerts;
    private readonly IDateTimeProvider _clock;
    private readonly OperationalAlertsOptions _options;
    private readonly ILogger<OperationalAlertService> _logger;

    public OperationalAlertService(
        IOperationalAlertRepository alerts,
        IDateTimeProvider clock,
        IOptions<OperationalAlertsOptions> options,
        ILogger<OperationalAlertService> logger)
    {
        _alerts = alerts;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<OperationalAlert> RaiseAsync(OperationalAlertRequest request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;

        // 1) Já há alerta ATIVO com a chave → incrementa (dedup), sem duplicar.
        var active = await _alerts.GetActiveByDedupKeyAsync(request.DedupKey, cancellationToken);
        if (active is not null)
        {
            active.RegisterOccurrence(now, request.LastError, request.EscalateTo);
            _alerts.Update(active);
            return active;
        }

        // 2) Houve um alerta resolvido/ignorado recente (dentro do cooldown) → reabre.
        var recent = await _alerts.GetMostRecentByDedupKeyAsync(request.DedupKey, cancellationToken);
        if (recent is not null && recent.IsTerminal()
            && (now - recent.UpdatedAt) < _options.ReopenCooldown)
        {
            recent.Reopen(now, request.LastError);
            _alerts.Update(recent);
            _logger.LogWarning("Alerta reaberto (dedup={DedupKey}, tipo={Type}).", request.DedupKey, request.Type);
            return recent;
        }

        // 3) Novo alerta.
        var alert = OperationalAlert.Raise(
            request.Type, request.Severity, request.DedupKey, request.Title, request.Description, request.Source, now,
            entityType: request.EntityType, entityId: request.EntityId,
            orderId: request.OrderId, paymentId: request.PaymentId, shipmentId: request.ShipmentId,
            operationalIssueId: request.OperationalIssueId, jobName: request.JobName, providerName: request.ProviderName,
            lastError: request.LastError, metadataJson: request.MetadataJson, correlationId: request.CorrelationId);

        _alerts.Add(alert);
        _logger.LogWarning(
            "Alerta operacional criado: {Type} (severidade={Severity}, dedup={DedupKey}).",
            request.Type, request.Severity, request.DedupKey);
        return alert;
    }

    public async Task ResolveByDedupKeyAsync(string dedupKey, string? note, CancellationToken cancellationToken)
    {
        var active = await _alerts.GetActiveByDedupKeyAsync(dedupKey, cancellationToken);
        if (active is null) return;
        active.AutoResolve(_clock.UtcNow, note);
        _alerts.Update(active);
    }
}
