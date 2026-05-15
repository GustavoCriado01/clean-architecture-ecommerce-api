using Mapster;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;

namespace Store.Application.Mapping;

public sealed class OrderMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<OrderItem, OrderItemDto>()
            .Map(dest => dest.UnitPrice, src => src.UnitPrice.ToDto())
            .Map(dest => dest.LineTotal, src => src.LineTotal.ToDto());

        config.NewConfig<Order, OrderDto>()
            .Map(dest => dest.ShippingAddress, src => src.ShippingAddress.ToDto())
            .Map(dest => dest.Subtotal, src => src.Subtotal.ToDto())
            .Map(dest => dest.ShippingCost, src => src.ShippingCost.ToDto())
            .Map(dest => dest.Discount, src => src.Discount.ToDto())
            .Map(dest => dest.Total, src => src.Total.ToDto())
            .Map(dest => dest.CreatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.CreatedAt, DateTimeKind.Utc)));

        config.NewConfig<Order, OrderSummaryDto>()
            .Map(dest => dest.Total, src => src.Total.ToDto())
            .Map(dest => dest.CreatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.CreatedAt, DateTimeKind.Utc)));
    }
}
