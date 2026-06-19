namespace Store.Application.Orders.Dtos;

/// <summary>Endereço de entrega do pedido (snapshot histórico + destinatário).</summary>
public sealed record OrderAddressDto(
    string RecipientName,
    string? RecipientPhone,
    string Street,
    string Number,
    string? Complement,
    string Neighborhood,
    string City,
    string State,
    string ZipCode,
    string Country);
