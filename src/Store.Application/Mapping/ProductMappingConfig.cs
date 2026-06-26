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
            .Map(dest => dest.EffectivePrice, src => src.EffectivePrice.ToDto())
            .Map(dest => dest.Images, src => src.Images.OrderBy(i => i.SortOrder));

        config.NewConfig<Product, ProductSummaryDto>()
            .Map(dest => dest.Price, src => src.Price.ToDto())
            .Map(dest => dest.PromotionalPrice, src => src.PromotionalPrice.ToDtoOrNull())
            .Map(dest => dest.EffectivePrice, src => src.EffectivePrice.ToDto())
            .Map(dest => dest.MainImageUrl, src => src.MainImage == null ? null : src.MainImage.Url);

        config.NewConfig<ProductImage, ProductImageDto>();
    }
}
