using Store.Domain.Payments;

namespace Store.Application.Common;

/// <summary>
/// Search filters for the admin payment listing. All fields are optional.
/// </summary>
public sealed record PaymentFilters(
    PaymentStatus? Status = null,
    Guid? OrderId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? OrderNumber = null);
