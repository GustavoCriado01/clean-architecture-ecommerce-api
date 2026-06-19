using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Customers;

/// <summary>
/// Item de lista de desejos: vínculo entre um cliente e um produto favoritado.
/// A unicidade (CustomerId, ProductId) é garantida pelo índice único no banco
/// e validada no caso de uso de toggle/add.
/// </summary>
public sealed class CustomerWishlistItem : AggregateRoot
{
    public Guid CustomerId { get; private set; }
    public Guid ProductId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private CustomerWishlistItem() { }

    public CustomerWishlistItem(Guid customerId, Guid productId, DateTime createdAt)
    {
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        if (productId == Guid.Empty) throw new DomainException("Produto é obrigatório.");

        CustomerId = customerId;
        ProductId = productId;
        CreatedAt = createdAt;
    }
}
