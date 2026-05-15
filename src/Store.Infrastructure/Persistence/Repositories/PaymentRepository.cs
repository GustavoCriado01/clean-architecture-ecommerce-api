using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Payments;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class PaymentRepository : IPaymentRepository
{
    private readonly StoreDbContext _db;

    public PaymentRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void Add(Payment payment) => _db.Payments.Add(payment);

    public void Update(Payment payment) => _db.Payments.Update(payment);
}
