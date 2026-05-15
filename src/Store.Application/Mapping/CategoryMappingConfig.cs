using Mapster;
using Store.Application.Categories.Dtos;
using Store.Domain.Categories;

namespace Store.Application.Mapping;

public sealed class CategoryMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Category, CategoryDto>();
    }
}
