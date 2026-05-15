using Store.Application.Common.Dtos;
using Store.Domain.Payments;

namespace Store.Application.Payments.Dtos;

public sealed record PaymentDto(
    Guid Id,
    Guid OrderId,
    MoneyDto Amount,
    string Method,
    PaymentStatus Status,
    string? RefusalReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ProcessedAt);
