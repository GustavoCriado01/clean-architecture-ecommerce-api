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
            // Created pode seguir para pagamento, ser cancelado, ou falhar tecnicamente
            // no checkout (pedido criado mas pagamento não pôde ser iniciado — ADR-034).
            [OrderStatus.Created] = new[] { OrderStatus.AwaitingPayment, OrderStatus.Canceled, OrderStatus.Failed },
            // AwaitingPayment pode expirar por timeout (job) quando não há pagamento.
            [OrderStatus.AwaitingPayment] = new[] { OrderStatus.Paid, OrderStatus.Canceled, OrderStatus.Expired, OrderStatus.Failed },
            // BUGFIX SPRINT — Refunded é status financeiro (exclusivo de Payment).
            // Pedidos sempre terminam em Canceled quando estornados. Transições
            // Paid→Refunded e Delivered→Refunded foram removidas.
            // ADR-034 — Paid/Preparing podem cair em RequiresManualReview (ex.: frete
            // falhou após o pagamento). O pedido NÃO é cancelado automaticamente: fica
            // retido para a operação resolver.
            [OrderStatus.Paid] = new[] { OrderStatus.Preparing, OrderStatus.Canceled, OrderStatus.RequiresManualReview },
            // NF-e: Preparing pode ir direto a Shipped (sem nota) ou passar pelo
            // fluxo de emissão (AwaitingInvoice → InvoiceIssued → Shipped). O admin
            // controla; nada é pulado automaticamente.
            [OrderStatus.Preparing] = new[] { OrderStatus.AwaitingInvoice, OrderStatus.Shipped, OrderStatus.Canceled, OrderStatus.RequiresManualReview },
            [OrderStatus.AwaitingInvoice] = new[] { OrderStatus.InvoiceIssued, OrderStatus.Canceled },
            [OrderStatus.InvoiceIssued] = new[] { OrderStatus.Shipped, OrderStatus.Canceled },
            [OrderStatus.Shipped] = new[] { OrderStatus.Delivered },
            [OrderStatus.Delivered] = Array.Empty<OrderStatus>(),
            [OrderStatus.Canceled] = Array.Empty<OrderStatus>(),
            // Refunded permanece no enum por compatibilidade com dados históricos
            // (rows antigas em OrderStatusHistory). Nenhuma transição leva a ele
            // a partir desta sprint — Order.Refund() foi removido.
            [OrderStatus.Refunded] = Array.Empty<OrderStatus>(),
            // ADR-034 — RequiresManualReview sai apenas por decisão explícita do
            // admin: retomar o fluxo (Preparing/Shipped) ou cancelar. Nunca volta sozinho.
            [OrderStatus.RequiresManualReview] = new[] { OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Canceled },
            [OrderStatus.Expired] = Array.Empty<OrderStatus>(),
            [OrderStatus.Failed] = Array.Empty<OrderStatus>(),
        };

    private readonly List<OrderItem> _items = new();

    public string OrderNumber { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    /// <summary>
    /// Carrinho de origem (ADR-040) — apenas rastreabilidade/correlação. NÃO é único:
    /// o carrinho é reutilizável; a proteção contra pedido duplicado vem da
    /// idempotência do checkout, não de unicidade em CartId.
    /// </summary>
    public Guid? CartId { get; private set; }
    /// <summary>Snapshot histórico do endereço de entrega (ADR-037).</summary>
    public OrderAddressSnapshot ShippingAddress { get; private set; } = null!;
    /// <summary>Snapshot histórico dos dados do cliente no momento da compra (ADR-037).</summary>
    public CustomerSnapshot CustomerSnapshot { get; private set; } = null!;
    /// <summary>Snapshot histórico do cupom aplicado (null quando não houve cupom).</summary>
    public CouponSnapshot? CouponSnapshot { get; private set; }
    /// <summary>Snapshot histórico do frete contratado.</summary>
    public ShippingSnapshot ShippingSnapshot { get; private set; } = null!;
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();
    public Money Subtotal { get; private set; } = null!;
    public Money ShippingCost { get; private set; } = null!;
    public Money Discount { get; private set; } = null!;
    public Money Total { get; private set; } = null!;
    public string? CouponCode { get; private set; }
    public OrderStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    /// <summary>
    /// Última alteração relevante do pedido (transição de status ou rastreio). Permite
    /// ordenar/relatar "última atividade" sem depender de varrer o histórico (ADR-048).
    /// Igual a <see cref="CreatedAt"/> na criação.
    /// </summary>
    public DateTime UpdatedAt { get; private set; }
    public string? TrackingCode { get; private set; }

    /// <summary>
    /// Status a partir dos quais o PRÓPRIO CLIENTE pode cancelar o pedido (ADR-048):
    /// apenas antes do envio. Depois de <see cref="OrderStatus.Shipped"/> o cancelamento
    /// passa a ser tratado por suporte/devolução. O admin segue regras próprias.
    /// </summary>
    private static readonly HashSet<OrderStatus> CustomerCancelableStatuses = new()
    {
        OrderStatus.Created,
        OrderStatus.AwaitingPayment,
        OrderStatus.Paid,
        OrderStatus.Preparing,
        OrderStatus.AwaitingInvoice,
        OrderStatus.InvoiceIssued,
    };

    /// <summary>Indica se o cliente pode cancelar este pedido por conta própria (antes do envio).</summary>
    public bool CanBeCanceledByCustomer => CustomerCancelableStatuses.Contains(Status);

    /// <summary>True quando o pedido já saiu para entrega (enviado ou entregue).</summary>
    public bool HasShipped => Status is OrderStatus.Shipped or OrderStatus.Delivered;

    private Order() { }

    /// <summary>
    /// Cria o pedido CONGELANDO os snapshots históricos (ADR-037): produto/preço por
    /// item, cliente, endereço (com destinatário), cupom e frete. Nada aqui depende
    /// do estado futuro das entidades mutáveis. Os parâmetros opcionais
    /// (<paramref name="categoryNames"/>, <paramref name="shippingEstimatedDays"/>,
    /// destinatário) enriquecem os snapshots quando o caller os resolve.
    /// </summary>
    public static Order Create(
        string orderNumber,
        Customer customer,
        Address shippingAddress,
        IEnumerable<(Product Product, int Quantity)> items,
        Money shippingCost,
        Coupon? coupon = null,
        DateTime? now = null,
        IReadOnlyDictionary<Guid, string>? categoryNames = null,
        int? shippingEstimatedDays = null,
        string? recipientName = null,
        string? recipientPhone = null,
        ShippingQuoteSource shippingSource = ShippingQuoteSource.ProviderQuote,
        string? shippingServiceName = null,
        string? shippingMessage = null,
        Guid? cartId = null)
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
        // Um único instante para CreatedAt e UpdatedAt (evita divergência de microssegundos).
        var createdAt = now ?? DateTime.UtcNow;

        var order = new Order
        {
            OrderNumber = orderNumber.Trim(),
            CustomerId = customer.Id,
            CartId = cartId,
            CustomerSnapshot = CustomerSnapshot.From(customer),
            ShippingAddress = OrderAddressSnapshot.From(
                shippingAddress,
                recipientName ?? customer.Name,
                recipientPhone ?? customer.Phone,
                customer.Document),
            ShippingCost = shippingCost,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            Status = OrderStatus.Created,
        };

        foreach (var (product, quantity) in materialized)
        {
            if (product is null) throw new DomainException("Produto é obrigatório.");
            if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");
            product.EnsureCanBeSold(quantity);

            var applied = product.EffectivePrice;
            var hasPromo = product.PromotionalPrice is not null;
            var categoryName = categoryNames is not null && categoryNames.TryGetValue(product.CategoryId, out var n)
                ? n
                : null;

            // IMPORTANTE: cada Money owned precisa ser uma INSTÂNCIA distinta. Quando
            // não há promoção, EffectivePrice === Price (mesma referência) — sem o
            // Copy, UnitPrice e OriginalUnitPrice compartilhariam o objeto e o EF
            // rejeitaria ("owned entity without any reference to its owner").
            order._items.Add(new OrderItem(
                product.Id,
                product.Name,
                product.Sku.Value,
                product.MainImage?.Url,
                product.CategoryId,
                categoryName,
                Copy(product.Price),
                Copy(applied),
                hasPromo ? PriceSource.PromotionalPrice : PriceSource.RegularPrice,
                quantity));
            subtotal = subtotal.Add(applied.Multiply(quantity));
        }

        order.Subtotal = subtotal;

        var discount = Money.Zero(currency);
        if (coupon is not null)
        {
            coupon.EnsureCanBeUsed(subtotal, now);
            discount = coupon.CalculateDiscount(subtotal);
            order.CouponCode = coupon.Code;
            // Copy: DiscountAmount do snapshot é instância distinta de order.Discount.
            order.CouponSnapshot = CouponSnapshot.From(coupon, Copy(discount));
        }
        order.Discount = discount;

        var total = subtotal.Add(shippingCost).Subtract(discount);
        if (total.IsNegative) total = Money.Zero(currency);
        order.Total = total;

        // Copy: Cost do snapshot é instância distinta de order.ShippingCost.
        // Source/Message registram se o frete foi cotado pelo provider ou estimado (ADR-039).
        order.ShippingSnapshot = new ShippingSnapshot(
            Copy(shippingCost),
            shippingEstimatedDays,
            shippingAddress.ZipCode,
            shippingServiceName,
            shippingSource,
            shippingMessage);

        order.Raise(new OrderCreatedDomainEvent(order.Id, customer.Id, total));
        return order;
    }

    // Cada Money owned precisa ser uma instância própria (EF não compartilha owned
    // entre navegações). Money é VO imutável — copiar é semanticamente neutro.
    private static Money Copy(Money money) => new(money.Amount, money.Currency);

    public void MarkAsAwaitingPayment() => TransitionTo(OrderStatus.AwaitingPayment);

    public void MarkAsPaid()
    {
        TransitionTo(OrderStatus.Paid);
        Raise(new OrderPaidDomainEvent(Id));
    }

    public void StartPreparing()
    {
        TransitionTo(OrderStatus.Preparing);
        Raise(new OrderPreparingDomainEvent(Id));
    }

    public void MarkAsAwaitingInvoice()
    {
        TransitionTo(OrderStatus.AwaitingInvoice);
        Raise(new OrderInvoicePendingDomainEvent(Id));
    }

    public void MarkInvoiceIssued()
    {
        TransitionTo(OrderStatus.InvoiceIssued);
        Raise(new OrderInvoiceIssuedDomainEvent(Id));
    }

    public void Ship()
    {
        TransitionTo(OrderStatus.Shipped);
        Raise(new OrderShippedDomainEvent(Id, TrackingCode));
    }

    public void MarkAsDelivered()
    {
        TransitionTo(OrderStatus.Delivered);
        Raise(new OrderDeliveredDomainEvent(Id));
    }

    public void Cancel(string? reason = null)
    {
        TransitionTo(OrderStatus.Canceled);
        Raise(new OrderCanceledDomainEvent(Id, reason));
    }

    /// <summary>
    /// Expira o pedido (timeout de pagamento). Acionado pelo Worker quando o prazo
    /// de <see cref="OrderStatus.AwaitingPayment"/> vence sem pagamento aprovado.
    /// </summary>
    public void Expire()
    {
        TransitionTo(OrderStatus.Expired);
        Raise(new OrderExpiredDomainEvent(Id));
    }

    /// <summary>
    /// Marca o pedido como falho por erro técnico de checkout (pagamento não pôde
    /// ser iniciado). Estado terminal comercial.
    /// </summary>
    public void Fail(string? reason = null)
    {
        TransitionTo(OrderStatus.Failed);
        Raise(new OrderFailedDomainEvent(Id, reason));
    }

    /// <summary>
    /// Coloca o pedido em revisão manual (ADR-034). Usado quando o fluxo automático
    /// não consegue decidir com segurança (ex.: criação de frete falhou após o
    /// pagamento). NÃO cancela o pedido — apenas o retém para a operação resolver.
    /// </summary>
    public void FlagForManualReview(string? reason = null)
    {
        TransitionTo(OrderStatus.RequiresManualReview);
        Raise(new OrderRequiresManualReviewDomainEvent(Id, reason));
    }

    // BUGFIX SPRINT — Order.Refund() removido. Refunded virou status
    // exclusivo de Payment. Para estornar um pedido use a operação combinada
    // "Cancel + payment.Refund" via IOrderCancellationService (Application).

    /// <summary>
    /// Define ou atualiza o código de rastreio. Permitido apenas após o
    /// pedido entrar em preparação (não faz sentido antes).
    /// </summary>
    public void SetTrackingCode(string trackingCode)
    {
        if (string.IsNullOrWhiteSpace(trackingCode))
            throw new DomainException("Código de rastreio não pode ser vazio.");
        if (Status is OrderStatus.Created or OrderStatus.AwaitingPayment or OrderStatus.Paid)
            throw new DomainException("Defina o código de rastreio apenas quando o pedido estiver em preparação ou enviado.");
        TrackingCode = trackingCode.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Indica se o pedido pode transicionar para <paramref name="next"/> a partir do
    /// status atual, sem lançar exceção. Útil para a camada de resiliência decidir
    /// fluxo (ex.: pagamento tardio) sem depender de try/catch.
    /// </summary>
    public bool CanTransitionTo(OrderStatus next) => AllowedTransitions[Status].Contains(next);

    private void TransitionTo(OrderStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
            throw new InvalidOrderStatusTransitionException(Status, next);
        Status = next;
        UpdatedAt = DateTime.UtcNow;
    }
}
