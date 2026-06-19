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

        // OrdersCount não vem do agregado Customer — é computado no
        // repositório (subquery) e setado pelo handler via construtor.
        // Mapeamento aqui ficaria sempre 0, então é deixado fora.
    }
}
