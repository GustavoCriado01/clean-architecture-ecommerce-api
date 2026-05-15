using Store.Domain.Payments;

namespace Store.Domain.Exceptions;

public sealed class InvalidPaymentStatusTransitionException : DomainException
{
    public PaymentStatus From { get; }
    public PaymentStatus To { get; }

    public InvalidPaymentStatusTransitionException(PaymentStatus from, PaymentStatus to)
        : base($"Transição inválida de pagamento: {from} -> {to}.")
    {
        From = from;
        To = to;
    }
}
