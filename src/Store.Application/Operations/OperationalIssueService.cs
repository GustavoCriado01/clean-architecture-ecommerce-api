using Microsoft.Extensions.Logging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Operations;

namespace Store.Application.Operations;

internal sealed class OperationalIssueService : IOperationalIssueService
{
    private readonly IOperationalIssueRepository _issues;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<OperationalIssueService> _logger;

    public OperationalIssueService(
        IOperationalIssueRepository issues,
        IDateTimeProvider clock,
        ILogger<OperationalIssueService> logger)
    {
        _issues = issues;
        _clock = clock;
        _logger = logger;
    }

    public async Task<OrderOperationalIssue> RaiseAsync(
        Guid orderId,
        OperationalIssueType type,
        OperationalIssueSeverity severity,
        string description,
        CancellationToken cancellationToken,
        Guid? paymentId = null,
        Guid? shipmentId = null,
        string? metadataJson = null,
        string? correlationId = null)
    {
        // Dedup: uma issue aberta do mesmo (pedido, tipo) basta. Reaproveita-a em
        // vez de poluir a fila com duplicatas (webhooks repetidos, retries do job).
        var existing = await _issues.GetOpenByOrderAndTypeAsync(orderId, type, cancellationToken);
        if (existing is not null)
        {
            _logger.LogInformation(
                "Issue operacional {Type} já aberta para o pedido {OrderId} (id={IssueId}); reaproveitando.",
                type, orderId, existing.Id);
            return existing;
        }

        var issue = OrderOperationalIssue.Open(
            orderId, type, severity, description, _clock.UtcNow,
            paymentId: paymentId, shipmentId: shipmentId, correlationId: correlationId, metadataJson: metadataJson);

        _issues.Add(issue);

        _logger.LogWarning(
            "Issue operacional criada: {Type} (severidade={Severity}) para o pedido {OrderId}. {Description}",
            type, severity, orderId, description);

        return issue;
    }
}
