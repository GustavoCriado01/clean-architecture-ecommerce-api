using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Payments;

public sealed class Payment : AggregateRoot
{
    private static readonly IReadOnlyDictionary<PaymentStatus, PaymentStatus[]> AllowedTransitions =
        new Dictionary<PaymentStatus, PaymentStatus[]>
        {
            [PaymentStatus.Pending] = new[] { PaymentStatus.Approved, PaymentStatus.Refused, PaymentStatus.Canceled },
            [PaymentStatus.Approved] = new[] { PaymentStatus.Refunded },
            [PaymentStatus.Refused] = Array.Empty<PaymentStatus>(),
            [PaymentStatus.Canceled] = Array.Empty<PaymentStatus>(),
            [PaymentStatus.Refunded] = Array.Empty<PaymentStatus>(),
        };

    public Guid OrderId { get; private set; }
    public Money Amount { get; private set; } = null!;
    public string Method { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? RefusalReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }

    private Payment() { }

    public Payment(Guid orderId, Money amount, string method, DateTime? now = null)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        if (amount is null) throw new DomainException("Valor é obrigatório.");
        if (amount.IsNegative || amount.IsZero)
            throw new DomainException("Valor do pagamento deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(method))
            throw new DomainException("Método de pagamento é obrigatório.");

        OrderId = orderId;
        Amount = amount;
        Method = method.Trim();
        Status = PaymentStatus.Pending;
        CreatedAt = now ?? DateTime.UtcNow;
    }

    public void Approve(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Approved);
        ProcessedAt = now ?? DateTime.UtcNow;
        Raise(new PaymentApprovedDomainEvent(Id, OrderId));
    }

    public void Refuse(string reason, DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo da recusa é obrigatório.");
        TransitionTo(PaymentStatus.Refused);
        RefusalReason = reason.Trim();
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    public void Cancel(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Canceled);
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    public void Refund(DateTime? now = null)
    {
        TransitionTo(PaymentStatus.Refunded);
        ProcessedAt = now ?? DateTime.UtcNow;
    }

    private void TransitionTo(PaymentStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new InvalidPaymentStatusTransitionException(Status, next);
        Status = next;
    }
}
