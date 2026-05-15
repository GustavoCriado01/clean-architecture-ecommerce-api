using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Store.Domain.ValueObjects;

namespace Store.Infrastructure.Persistence.Conversions;

internal sealed class SkuConverter : ValueConverter<Sku, string>
{
    public SkuConverter() : base(
        sku => sku.Value,
        value => new Sku(value))
    {
    }
}
