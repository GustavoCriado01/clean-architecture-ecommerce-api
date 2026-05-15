using Store.Application.Common.Dtos;
using Store.Application.Customers.Dtos;
using Store.Domain.Customers;
using Store.Domain.ValueObjects;

namespace Store.Application.Mapping;

internal static class MappingExtensions
{
    public static MoneyDto ToDto(this Money money) => new(money.Amount, money.Currency);

    public static MoneyDto? ToDtoOrNull(this Money? money) =>
        money is null ? null : new MoneyDto(money.Amount, money.Currency);

    public static AddressDto ToDto(this Address address) => new(
        address.Street,
        address.Number,
        address.Complement,
        address.Neighborhood,
        address.City,
        address.State,
        address.ZipCode,
        address.Country);

    public static CustomerAddressDto ToDto(this CustomerAddress customerAddress) =>
        new(customerAddress.Id, customerAddress.Address.ToDto(), customerAddress.IsPrimary);
}
