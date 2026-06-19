using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Operations;

/// <summary>
/// Registro de idempotência de eventos externos (webhooks de pagamento/frete) —
/// ADR-036. A combinação <see cref="Provider"/> + <see cref="ProviderEventId"/> é
/// única: se um evento já foi processado, o reprocessamento é um no-op e o handler
/// responde idempotentemente ao provider (sem duplicar pedido/frete/movimento/e-mail).
/// </summary>
public sealed class ProcessedExternalEvent : Entity
{
    public string Provider { get; private set; } = null!;
    public string ProviderEventId { get; private set; } = null!;
    public string EventType { get; private set; } = null!;
    public Guid? OrderId { get; private set; }
    public Guid? PaymentId { get; private set; }
    public DateTime ProcessedAt { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? ResultHash { get; private set; }

    private ProcessedExternalEvent() { }

    public ProcessedExternalEvent(
        string provider,
        string providerEventId,
        string eventType,
        DateTime processedAt,
        Guid? orderId = null,
        Guid? paymentId = null,
        string? correlationId = null,
        string? resultHash = null)
    {
        if (string.IsNullOrWhiteSpace(provider)) throw new DomainException("Provider é obrigatório.");
        if (string.IsNullOrWhiteSpace(providerEventId)) throw new DomainException("ProviderEventId é obrigatório.");
        if (string.IsNullOrWhiteSpace(eventType)) throw new DomainException("EventType é obrigatório.");

        Provider = provider.Trim();
        ProviderEventId = providerEventId.Trim();
        EventType = eventType.Trim();
        ProcessedAt = processedAt;
        OrderId = orderId;
        PaymentId = paymentId;
        CorrelationId = correlationId?.Trim();
        ResultHash = resultHash;
    }
}
