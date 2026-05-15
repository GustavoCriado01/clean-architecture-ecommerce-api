namespace Store.Application.Customers.Dtos;

public sealed record CustomerDto(
    Guid Id,
    string Name,
    string Email,
    IReadOnlyList<CustomerAddressDto> Addresses);
