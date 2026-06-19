using Store.Domain.Payments;

namespace Store.Application.Abstractions.Persistence;

public interface ISavedPaymentMethodRepository
{
    Task<IReadOnlyList<SavedPaymentMethod>> ListByCustomerAsync(
        Guid customerId,
        CancellationToken cancellationToken);

    Task<SavedPaymentMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(SavedPaymentMethod method);
    void Update(SavedPaymentMethod method);
    void Remove(SavedPaymentMethod method);
}
