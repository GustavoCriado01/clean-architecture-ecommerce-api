using Mapster;
using Store.Application.Common.Dtos;
using Store.Application.Orders.Dtos;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;

namespace Store.Application.Mapping;

public sealed class OrderMappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        // Money → MoneyDto global: permite mapear os Money aninhados dos snapshots
        // (item, cupom, frete) sem .ToDto por campo.
        config.NewConfig<Money, MoneyDto>()
            .Map(dest => dest.Amount, src => src.Amount)
            .Map(dest => dest.Currency, src => src.Currency);

        config.NewConfig<OrderAddressSnapshot, OrderAddressDto>();
        config.NewConfig<CustomerSnapshot, OrderCustomerDto>();
        config.NewConfig<CouponSnapshot, OrderCouponDto>();
        config.NewConfig<ShippingSnapshot, OrderShippingDto>();

        config.NewConfig<OrderItem, OrderItemDto>()
            .Map(dest => dest.UnitPrice, src => src.UnitPrice.ToDto())
            .Map(dest => dest.OriginalUnitPrice, src => src.OriginalUnitPrice.ToDto())
            .Map(dest => dest.PromotionalUnitPrice, src => src.PromotionalUnitPrice.ToDtoOrNull())
            .Map(dest => dest.LineTotal, src => src.LineTotal.ToDto());

        config.NewConfig<Order, OrderDto>()
            .Map(dest => dest.Customer, src => src.CustomerSnapshot)
            .Map(dest => dest.ShippingAddress, src => src.ShippingAddress)
            .Map(dest => dest.Coupon, src => src.CouponSnapshot)
            .Map(dest => dest.Shipping, src => src.ShippingSnapshot)
            .Map(dest => dest.Subtotal, src => src.Subtotal.ToDto())
            .Map(dest => dest.ShippingCost, src => src.ShippingCost.ToDto())
            .Map(dest => dest.Discount, src => src.Discount.ToDto())
            .Map(dest => dest.Total, src => src.Total.ToDto())
            .Map(dest => dest.CreatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.CreatedAt, DateTimeKind.Utc)))
            .Map(dest => dest.UpdatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.UpdatedAt, DateTimeKind.Utc)));

        config.NewConfig<Order, OrderSummaryDto>()
            .Map(dest => dest.Total, src => src.Total.ToDto())
            .Map(dest => dest.CreatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.CreatedAt, DateTimeKind.Utc)))
            .Map(dest => dest.UpdatedAt, src => new DateTimeOffset(
                DateTime.SpecifyKind(src.UpdatedAt, DateTimeKind.Utc)));
    }
}
