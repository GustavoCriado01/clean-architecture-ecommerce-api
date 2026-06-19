using Store.Domain.Customers;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Projection returned by <see cref="ICustomerRepository.SearchAsync"/> so the
/// repository can compute aggregated values (e.g. orders count) in the same
/// SQL roundtrip without leaking <c>Application</c> DTOs into the persistence
/// abstraction.
/// </summary>
public sealed record CustomerSearchProjection(Customer Customer, int OrdersCount);
