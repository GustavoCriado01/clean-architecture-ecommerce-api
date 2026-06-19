using Store.Domain.Common;
using Store.Domain.Customers;
using Store.Domain.Exceptions;

namespace Store.Domain.Orders;

/// <summary>
/// Snapshot histórico dos dados do cliente no momento da compra (ADR-037). Se o
/// cliente renomear/trocar e-mail depois, o pedido (e seus e-mails) preserva os
/// dados originais. LGPD: documento é opcional e não deve sair em endpoints públicos.
/// </summary>
public sealed class CustomerSnapshot : ValueObject
{
    public string Name { get; }
    public string Email { get; }
    public string? Phone { get; }
    public string? Document { get; }
    public CustomerType? Type { get; }

    private CustomerSnapshot() { Name = null!; Email = null!; }

    public CustomerSnapshot(string name, string email, string? phone, string? document, CustomerType? type)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Nome do cliente é obrigatório.");
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("E-mail do cliente é obrigatório.");

        Name = name.Trim();
        Email = email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Document = string.IsNullOrWhiteSpace(document) ? null : document.Trim();
        Type = type;
    }

    public static CustomerSnapshot From(Customer customer)
    {
        if (customer is null) throw new DomainException("Cliente é obrigatório.");
        return new CustomerSnapshot(
            customer.Name, customer.Email.Value, customer.Phone, customer.Document, customer.Type);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Name;
        yield return Email;
        yield return Phone;
        yield return Document;
        yield return Type;
    }
}
