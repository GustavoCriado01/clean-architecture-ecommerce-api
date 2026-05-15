using Store.Domain.Common;
using Store.Domain.Coupons;
using Store.Domain.Customers;
using Store.Domain.Exceptions;
using Store.Domain.Products;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

public sealed class Order : AggregateRoot
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> AllowedTransitions =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.Created] = new[] { OrderStatus.AwaitingPayment, OrderStatus.Canceled },
            [OrderStatus.AwaitingPayment] = new[] { OrderStatus.Paid, OrderStatus.Canceled },
            [OrderStatus.Paid] = new[] { OrderStatus.Preparing, OrderStatus.Refunded },
            [OrderStatus.Preparing] = new[] { OrderStatus.Shipped, OrderStatus.Canceled },
            [OrderStatus.Shipped] = new[] { OrderStatus.Delivered },
            [OrderStatus.Delivered] = new[] { OrderStatus.Refunded },
            [OrderStatus.Canceled] = Array.Empty<OrderStatus>(),
            [OrderStatus.Refunded] = Array.Empty<OrderStatus>(),
        };

    private readonly List<OrderItem> _items = new();

    public string OrderNumber { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    public Address ShippingAddress { get; private set; } = null!;
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();
    public Money Subtotal { get; private set; } = null!;
    public Money ShippingCost { get; private set; } = null!;
    public Money Discount { get; private set; } = null!;
    public Money Total { get; private set; } = null!;
    public string? CouponCode { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Order() { }

    public static Order Create(
        string orderNumber,
        Customer customer,
        Address shippingAddress,
        IEnumerable<(Product Product, int Quantity)> items,
        Money shippingCost,
        Coupon? coupon = null,
        DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new DomainException("Número do pedido é obrigatório.");
        if (customer is null) throw new DomainException("Cliente é obrigatório.");
        if (shippingAddress is null) throw new DomainException("Endereço de entrega é obrigatório.");
        if (items is null) throw new DomainException("Itens são obrigatórios.");
        if (shippingCost is null) throw new DomainException("Frete é obrigatório.");
        if (shippingCost.IsNegative) throw new DomainException("Frete não pode ser negativo.");

        var materialized = items.ToList();
        if (materialized.Count == 0)
            throw new DomainException("Pedido deve ter pelo menos um item.");

        var currency = shippingCost.Currency;
        var subtotal = Money.Zero(currency);

        var order = new Order
        {
            OrderNumber = orderNumber.Trim(),
            CustomerId = customer.Id,
            ShippingAddress = shippingAddress,
            ShippingCost = shippingCost,
            CreatedAt = now ?? DateTime.UtcNow,
            Status = OrderStatus.Created,
        };

        foreach (var (product, quantity) in materialized)
        {
            if (product is null) throw new DomainException("Produto é obrigatório.");
            if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");
            product.EnsureCanBeSold(quantity);

            order._items.Add(new OrderItem(product.Id, product.Name, product.EffectivePrice, quantity));
            subtotal = subtotal.Add(product.EffectivePrice.Multiply(quantity));
        }

        order.Subtotal = subtotal;

        var discount = Money.Zero(currency);
        if (coupon is not null)
        {
            coupon.EnsureCanBeUsed(subtotal, now);
            discount = coupon.CalculateDiscount(subtotal);
            order.CouponCode = coupon.Code;
        }
        order.Discount = discount;

        var total = subtotal.Add(shippingCost).Subtract(discount);
        if (total.IsNegative) total = Money.Zero(currency);
        order.Total = total;

        order.Raise(new OrderCreatedDomainEvent(order.Id, customer.Id, total));
        return order;
    }

    public void MarkAsAwaitingPayment() => TransitionTo(OrderStatus.AwaitingPayment);

    public void MarkAsPaid()
    {
        TransitionTo(OrderStatus.Paid);
        Raise(new OrderPaidDomainEvent(Id));
    }

    public void StartPreparing() => TransitionTo(OrderStatus.Preparing);

    public void Ship() => TransitionTo(OrderStatus.Shipped);

    public void MarkAsDelivered() => TransitionTo(OrderStatus.Delivered);

    public void Cancel(string? reason = null)
    {
        TransitionTo(OrderStatus.Canceled);
        Raise(new OrderCanceledDomainEvent(Id, reason));
    }

    public void Refund() => TransitionTo(OrderStatus.Refunded);

    private void TransitionTo(OrderStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new InvalidOrderStatusTransitionException(Status, next);
        Status = next;
    }
}
