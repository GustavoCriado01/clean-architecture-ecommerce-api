using Store.Domain.Orders;

namespace Store.Domain.Exceptions;

public sealed class InvalidOrderStatusTransitionException : DomainException
{
    public OrderStatus From { get; }
    public OrderStatus To { get; }

    public InvalidOrderStatusTransitionException(OrderStatus from, OrderStatus to)
        : base($"Transição inválida de pedido: {from} -> {to}.")
    {
        From = from;
        To = to;
    }
}
