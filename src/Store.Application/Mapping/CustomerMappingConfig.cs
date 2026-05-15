using Mapster;
using Store.Application.Customers.Dtos;
using Store.Domain.Customers;

namespace Store.Application.Mapping;

public sealed class CustomerMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Customer, CustomerDto>()
            .Map(dest => dest.Email, src => src.Email.Value)
            .Map(dest => dest.Addresses, src => src.Addresses
                .Select(a => a.ToDto())
                .ToList());
    }
}
