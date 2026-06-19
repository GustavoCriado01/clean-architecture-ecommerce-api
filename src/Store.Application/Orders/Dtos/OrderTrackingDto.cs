using Store.Application.Abstractions.Services;
using Store.Domain.Orders;

namespace Store.Application.Orders.Dtos;

public sealed record OrderStatusHistoryDto(
    Guid Id,
    OrderStatus? PreviousStatus,
    OrderStatus NewStatus,
    Guid? ChangedByUserId,
    string? ChangedByRole,
    string? ChangedByUserName,
    string? Reason,
    DateTime CreatedAt);

public sealed record OrderTrackingDto(
    Guid OrderId,
    string OrderNumber,
    Guid CustomerId,
    OrderStatus Status,
    string? TrackingCode,
    DateTime CreatedAt,
    IReadOnlyList<OrderStatusHistoryDto> History,
    TrackingInfo? Tracking);
