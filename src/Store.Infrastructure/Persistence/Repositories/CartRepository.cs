using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Carts;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class CartRepository : ICartRepository
{
    private readonly StoreDbContext _db;

    public CartRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Carts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Cart?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken) =>
        _db.Carts.FirstOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);

    public void Add(Cart cart) => _db.Carts.Add(cart);

    public void Update(Cart cart) => _db.Carts.Update(cart);
}
