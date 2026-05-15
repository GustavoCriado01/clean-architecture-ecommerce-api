using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Customers;

public sealed class Customer : AggregateRoot
{
    private readonly List<CustomerAddress> _addresses = new();

    public string Name { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    public IReadOnlyCollection<CustomerAddress> Addresses => _addresses.AsReadOnly();

    private Customer() { }

    public Customer(string name, Email email)
    {
        if (email is null) throw new DomainException("E-mail é obrigatório.");
        SetName(name);
        Email = email;
    }

    public void Rename(string name) => SetName(name);

    public void ChangeEmail(Email email)
    {
        Email = email ?? throw new DomainException("E-mail é obrigatório.");
    }

    public Guid AddAddress(Address address, bool isPrimary)
    {
        if (address is null) throw new DomainException("Endereço é obrigatório.");

        if (isPrimary)
        {
            foreach (var existing in _addresses)
                existing.UnmarkAsPrimary();
        }

        var customerAddress = new CustomerAddress(address, isPrimary);
        _addresses.Add(customerAddress);
        return customerAddress.Id;
    }

    public void RemoveAddress(Guid addressId)
    {
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new DomainException("Endereço não encontrado.");
        _addresses.Remove(target);
    }

    public void MarkAddressAsPrimary(Guid addressId)
    {
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new DomainException("Endereço não encontrado.");

        foreach (var existing in _addresses)
            existing.UnmarkAsPrimary();

        target.MarkAsPrimary();
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome é obrigatório.");
        var trimmed = name.Trim();
        if (trimmed.Length is < 3 or > 200)
            throw new DomainException("Nome deve ter entre 3 e 200 caracteres.");
        Name = trimmed;
    }
}
