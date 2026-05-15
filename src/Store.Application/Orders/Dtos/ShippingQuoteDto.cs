using Store.Application.Common.Dtos;

namespace Store.Application.Orders.Dtos;

public sealed record ShippingQuoteDto(MoneyDto Cost);
