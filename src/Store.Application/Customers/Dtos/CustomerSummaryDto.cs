namespace Store.Application.Customers.Dtos;

public sealed record CustomerSummaryDto(
    Guid Id,
    string Name,
    string Email,
    string? Phone,
    int AddressCount,
    int OrdersCount,
    // Delete lógico (ADR-038). Não é anonimização LGPD.
    bool IsDeleted = false,
    DateTime? DeletedAt = null,
    string? DeleteReason = null);
