namespace Store.Application.Categories.Dtos;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    string Slug,
    bool IsActive,
    // Delete lógico (ADR-038). Mapeado por nome via Mapster a partir da entidade.
    bool IsDeleted = false,
    DateTime? DeletedAt = null,
    string? DeleteReason = null);
