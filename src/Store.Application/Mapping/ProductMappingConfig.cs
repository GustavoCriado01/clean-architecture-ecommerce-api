using Mapster;
using Store.Application.Products.Dtos;
using Store.Domain.Products;

namespace Store.Application.Mapping;

public sealed class ProductMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Product, ProductDto>()
            .Map(dest => dest.Price, src => src.Price.ToDto())
            .Map(dest => dest.PromotionalPrice, src => src.PromotionalPrice.ToDtoOrNull())
            .Map(dest => dest.EffectivePrice, src => src.EffectivePrice.ToDto());

        config.NewConfig<Product, ProductSummaryDto>()
            .Map(dest => dest.EffectivePrice, src => src.EffectivePrice.ToDto());
    }
}
