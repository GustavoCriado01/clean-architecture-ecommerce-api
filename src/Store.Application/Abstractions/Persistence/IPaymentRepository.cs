using Store.Domain.Payments;

namespace Store.Application.Abstractions.Persistence;

public interface IPaymentRepository
{
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    void Add(Payment payment);
    void Update(Payment payment);
}
