namespace Store.Application.Reviews;

public sealed record ReviewDto(
    Guid Id,
    Guid ProductId,
    string CustomerName,
    int Rating,
    string Comment,
    DateTime CreatedAt,
    string? AdminReply,
    DateTime? AdminReplyAt,
    bool AdminLoved,
    bool AdminResolved,
    int LovedCount,
    bool LovedByMe,
    bool Mine);

public sealed record ProductReviewsDto(
    IReadOnlyList<ReviewDto> Items,
    int Total,
    int Page,
    int PageSize,
    double Average,
    int Count,
    ReviewDto? Mine);

public sealed record TopRatedProductDto(
    Guid ProductId,
    string Name,
    string Sku,
    string? ImageUrl,
    double Average,
    int Count);

public sealed record ToggleLoveResultDto(bool Loved, int LovedCount);

public sealed record AdminReviewDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string CustomerName,
    int Rating,
    string Comment,
    DateTime CreatedAt,
    string? AdminReply,
    bool AdminLoved,
    bool AdminResolved,
    int LovedCount);

public sealed record AdminReviewsPageDto(
    IReadOnlyList<AdminReviewDto> Items,
    int Total,
    int Page,
    int PageSize);
