using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository : ICustomerRepository
{
    private readonly StoreDbContext _db;

    public CustomerRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var target = new Email(email);
        return _db.Customers
            .AnyAsync(c => c.Email == target, cancellationToken);
    }

    public void Add(Customer customer) => _db.Customers.Add(customer);

    public void Update(Customer customer) => _db.Customers.Update(customer);
}
