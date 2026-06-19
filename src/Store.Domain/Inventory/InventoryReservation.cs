using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Inventory;

/// <summary>
/// Reserva de estoque de um produto para um pedido, com prazo de expiração.
/// Separa estoque físico (Product.Stock) de estoque disponível
/// (físico − reservas ativas), permitindo concorrência segura no "último item":
///
///   Active   → segura disponibilidade (não mexe no físico)
///   Consumed → pagamento aprovado: físico foi decrementado
///   Released → pagamento recusado/cancelado antes do consumo: devolve disponibilidade
///   Expired  → prazo vencido sem pagamento: devolve disponibilidade
/// </summary>
public sealed class InventoryReservation : AggregateRoot
{
    public Guid ProductId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid CustomerId { get; private set; }
    public int Quantity { get; private set; }
    public ReservationStatus Status { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ConsumedAt { get; private set; }
    public DateTime? ReleasedAt { get; private set; }

    private InventoryReservation() { }

    public InventoryReservation(
        Guid productId,
        Guid orderId,
        Guid customerId,
        int quantity,
        DateTime createdAt,
        DateTime expiresAt)
    {
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        if (quantity <= 0) throw new DomainException("Quantidade deve ser maior que zero.");
        if (expiresAt <= createdAt) throw new DomainException("Expiração deve ser futura.");

        ProductId = productId;
        OrderId = orderId;
        CustomerId = customerId;
        Quantity = quantity;
        Status = ReservationStatus.Active;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public bool IsActive => Status == ReservationStatus.Active;

    public void Consume(DateTime now)
    {
        EnsureActive("consumir");
        Status = ReservationStatus.Consumed;
        ConsumedAt = now;
    }

    public void Release(DateTime now)
    {
        EnsureActive("liberar");
        Status = ReservationStatus.Released;
        ReleasedAt = now;
    }

    public void Expire(DateTime now)
    {
        EnsureActive("expirar");
        Status = ReservationStatus.Expired;
        ReleasedAt = now;
    }

    private void EnsureActive(string action)
    {
        if (Status != ReservationStatus.Active)
            throw new DomainException($"Não é possível {action} uma reserva no estado {Status}.");
    }
}
