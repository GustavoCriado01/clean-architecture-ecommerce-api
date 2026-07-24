namespace Store.Application.Customers.Dtos;

public sealed record CustomerDto(
    Guid Id,
    string Name,
    string Email,
    string? Phone,
    IReadOnlyList<CustomerAddressDto> Addresses);
