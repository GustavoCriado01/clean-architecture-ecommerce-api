using Store.Domain.Orders;

namespace Store.Application.Common;

/// <summary>
/// Search filters for the admin order listing. All fields are optional;
/// missing values mean "no constraint."
/// </summary>
public sealed record OrderFilters(
    OrderStatus? Status = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    Guid? CustomerId = null,
    string? OrderNumber = null);
