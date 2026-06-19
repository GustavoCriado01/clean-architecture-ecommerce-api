using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class SavedPaymentMethodRepository : ISavedPaymentMethodRepository
{
    private readonly StoreDbContext _db;

    public SavedPaymentMethodRepository(StoreDbContext db) => _db = db;

    public async Task<IReadOnlyList<SavedPaymentMethod>> ListByCustomerAsync(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        return await _db.SavedPaymentMethods
            .Where(s => s.CustomerId == customerId)
            .OrderByDescending(s => s.IsDefault)
            .ThenByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<SavedPaymentMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.SavedPaymentMethods.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public void Add(SavedPaymentMethod method) => _db.SavedPaymentMethods.Add(method);
    public void Update(SavedPaymentMethod method) => _db.SavedPaymentMethods.Update(method);
    public void Remove(SavedPaymentMethod method) => _db.SavedPaymentMethods.Remove(method);
}
