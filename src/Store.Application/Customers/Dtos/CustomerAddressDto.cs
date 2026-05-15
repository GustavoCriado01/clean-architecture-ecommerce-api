namespace Store.Application.Customers.Dtos;

public sealed record CustomerAddressDto(
    Guid Id,
    AddressDto Address,
    bool IsPrimary);
