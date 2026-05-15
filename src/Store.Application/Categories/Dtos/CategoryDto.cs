namespace Store.Application.Categories.Dtos;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    string Slug,
    bool IsActive);
