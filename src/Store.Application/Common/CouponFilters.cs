namespace Store.Application.Common;

public sealed record CouponFilters(
    string? Code = null,
    bool? IsActive = null,
    // Delete lógico (ADR-038): por padrão a listagem operacional oculta removidos.
    SoftDeleteScope Scope = SoftDeleteScope.NotDeleted);
