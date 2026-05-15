namespace Store.Domain.Payments;

public enum PaymentStatus
{
    Pending = 1,
    Approved = 2,
    Refused = 3,
    Canceled = 4,
    Refunded = 5
}
