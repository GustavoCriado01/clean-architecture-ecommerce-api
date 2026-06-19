using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Customers;

public sealed class CustomerAddress : Entity
{
    public Address Address { get; private set; } = null!;
    public bool IsPrimary { get; private set; }

    private CustomerAddress() { }

    internal CustomerAddress(Address address, bool isPrimary)
    {
        Address = address ?? throw new DomainException("Endereço é obrigatório.");
        IsPrimary = isPrimary;
    }

    internal void MarkAsPrimary() => IsPrimary = true;
    internal void UnmarkAsPrimary() => IsPrimary = false;

    internal void ChangeAddress(Address address) =>
        Address = address ?? throw new DomainException("Endereço é obrigatório.");
}
