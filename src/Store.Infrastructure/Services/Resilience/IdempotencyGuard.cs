using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Operations;

namespace Store.Infrastructure.Services.Resilience;

/// <summary>
/// Idempotência de eventos externos (ADR-036) apoiada em <see cref="ProcessedExternalEvent"/>.
/// O <see cref="MarkProcessed"/> apenas encena o INSERT — entra na MESMA UnitOfWork do
/// efeito, garantindo "processou o evento" e "aplicou o efeito" atômicos.
/// </summary>
internal sealed class IdempotencyGuard : IIdempotencyGuard
{
    private readonly IProcessedExternalEventRepository _events;
    private readonly IDateTimeProvider _clock;

    public IdempotencyGuard(IProcessedExternalEventRepository events, IDateTimeProvider clock)
    {
        _events = events;
        _clock = clock;
    }

    public Task<bool> HasProcessedAsync(string provider, string providerEventId, CancellationToken cancellationToken) =>
        _events.ExistsAsync(provider, providerEventId, cancellationToken);

    public void MarkProcessed(
        string provider,
        string providerEventId,
        string eventType,
        Guid? orderId = null,
        Guid? paymentId = null,
        string? correlationId = null)
    {
        _events.Add(new ProcessedExternalEvent(
            provider, providerEventId, eventType, _clock.UtcNow,
            orderId: orderId, paymentId: paymentId, correlationId: correlationId));
    }
}
