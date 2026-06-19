using Store.Application.Common;

namespace Store.Api.Common;

/// <summary>
/// Wire-shape for paginated responses. Mirrors <see cref="PagedResult{T}"/>
/// but renames <c>Items</c> → <c>data</c> and <c>TotalCount</c> → <c>total</c>
/// to match the Phase 11 API contract.
/// </summary>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Data,
    int Page,
    int PageSize,
    long Total,
    int TotalPages);

public static class PagedResponseExtensions
{
    public static PagedResponse<T> ToResponse<T>(this PagedResult<T> result) =>
        new(result.Items, result.Page, result.PageSize, result.TotalCount, result.TotalPages);
}
