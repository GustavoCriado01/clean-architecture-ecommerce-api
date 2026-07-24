using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Orders;

/// <summary>
/// Snapshot histórico do endereço de entrega do pedido (ADR-037). Dedicado ao
/// pedido (não reutiliza o <see cref="Address"/> genérico) para carregar também o
/// destinatário (nome/telefone/documento). Se o cliente alterar o endereço depois,
/// o pedido permanece com os dados da compra.
/// </summary>
public sealed class OrderAddressSnapshot : ValueObject
{
    public string RecipientName { get; }
    public string? RecipientPhone { get; }
    public string? RecipientDocument { get; }
    public string Street { get; }
    public string Number { get; }
    public string? Complement { get; }
    public string Neighborhood { get; }
    public string City { get; }
    public string State { get; }
    public string ZipCode { get; }
    public string Country { get; }

    // Construtor do EF (materialização). Inicializa as props não-anuláveis com null!
    // — o EF preenche os valores reais ao hidratar. Mesmo padrão de CustomerSnapshot.
    private OrderAddressSnapshot()
    {
        RecipientName = null!;
        Street = null!;
        Number = null!;
        Neighborhood = null!;
        City = null!;
        State = null!;
        ZipCode = null!;
        Country = null!;
    }

    public OrderAddressSnapshot(
        string recipientName,
        string? recipientPhone,
        string? recipientDocument,
        string street,
        string number,
        string? complement,
        string neighborhood,
        string city,
        string state,
        string zipCode,
        string country)
    {
        Required(recipientName, "Destinatário");
        Required(street, "Logradouro");
        Required(number, "Número");
        Required(neighborhood, "Bairro");
        Required(city, "Cidade");
        Required(state, "Estado");
        Required(zipCode, "CEP");
        Required(country, "País");

        RecipientName = recipientName.Trim();
        RecipientPhone = Clean(recipientPhone);
        RecipientDocument = Clean(recipientDocument);
        Street = street.Trim();
        Number = number.Trim();
        Complement = Clean(complement);
        Neighborhood = neighborhood.Trim();
        City = city.Trim();
        State = state.Trim();
        ZipCode = zipCode.Trim();
        Country = country.Trim();
    }

    /// <summary>Cria o snapshot a partir de um <see cref="Address"/> + destinatário.</summary>
    public static OrderAddressSnapshot From(
        Address address, string recipientName, string? recipientPhone, string? recipientDocument)
    {
        if (address is null) throw new DomainException("Endereço é obrigatório.");
        return new OrderAddressSnapshot(
            recipientName, recipientPhone, recipientDocument,
            address.Street, address.Number, address.Complement, address.Neighborhood,
            address.City, address.State, address.ZipCode, address.Country);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Required(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{field} é obrigatório.");
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return RecipientName;
        yield return RecipientPhone;
        yield return RecipientDocument;
        yield return Street;
        yield return Number;
        yield return Complement;
        yield return Neighborhood;
        yield return City;
        yield return State;
        yield return ZipCode;
        yield return Country;
    }
}
