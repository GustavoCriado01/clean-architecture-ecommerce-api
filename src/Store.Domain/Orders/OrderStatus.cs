namespace Store.Domain.Orders;

public enum OrderStatus
{
    Created = 1,
    AwaitingPayment = 2,
    Paid = 3,
    Preparing = 4,
    Shipped = 5,
    Delivered = 6,
    Canceled = 7,
    Refunded = 8
}
