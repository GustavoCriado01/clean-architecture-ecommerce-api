using Store.Domain.Reviews;

namespace Store.Application.Reviews;

internal static class ReviewMapping
{
    public static ReviewDto ToDto(ProductReview r, int lovedCount, bool lovedByMe, bool mine) => new(
        r.Id,
        r.ProductId,
        r.CustomerName,
        r.Rating,
        r.Comment,
        r.CreatedAt,
        r.AdminReply,
        r.AdminReplyAt,
        r.AdminLoved,
        r.AdminResolved,
        lovedCount,
        lovedByMe,
        mine);
}
