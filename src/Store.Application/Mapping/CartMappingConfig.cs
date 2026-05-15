using Mapster;
using Store.Application.Carts.Dtos;
using Store.Domain.Carts;

namespace Store.Application.Mapping;

public sealed class CartMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<CartItem, CartItemDto>()
            .Map(dest => dest.UnitPrice, src => src.UnitPrice.ToDto())
            .Map(dest => dest.LineTotal, src => src.LineTotal.ToDto());

        config.NewConfig<Cart, CartDto>()
            .Map(dest => dest.Total, src => src.Total.ToDto());
    }
}
