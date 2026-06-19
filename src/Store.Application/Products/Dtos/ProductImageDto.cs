namespace Store.Application.Products.Dtos;

public sealed record ProductImageDto(
    Guid Id,
    string Url,
    string? ThumbnailUrl,
    string AltText,
    int SortOrder,
    bool IsMain,
    string ContentType,
    long SizeBytes,
    DateTime CreatedAt);
