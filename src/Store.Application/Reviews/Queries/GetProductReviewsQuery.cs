using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Domain.Reviews;

namespace Store.Application.Reviews.Queries;

/// <summary>
/// Avaliações de um produto (paginadas) + média/contagem + reações. Quando há
/// cliente logado, marca "amei" do próprio e devolve a avaliação dele (Mine).
/// </summary>
public sealed record GetProductReviewsQuery(
    Guid ProductId,
    Guid? CurrentCustomerId,
    int Page = 1,
    int PageSize = 10) : IQuery<ProductReviewsDto>;

internal sealed class GetProductReviewsQueryHandler : IQueryHandler<GetProductReviewsQuery, ProductReviewsDto>
{
    private readonly IReviewRepository _reviews;

    public GetProductReviewsQueryHandler(IReviewRepository reviews) => _reviews = reviews;

    public async Task<ProductReviewsDto> HandleAsync(GetProductReviewsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var page = await _reviews.ListByProductAsync(query.ProductId, pagination, cancellationToken);
        var aggregate = await _reviews.GetAggregateAsync(query.ProductId, cancellationToken);

        var ids = page.Items.Select(r => r.Id).ToList();
        var counts = await _reviews.CountReactionsAsync(ids, cancellationToken);
        var lovedByMe = query.CurrentCustomerId is { } cid
            ? await _reviews.LovedReviewIdsAsync(ids, cid, cancellationToken)
            : (IReadOnlySet<Guid>)new HashSet<Guid>();

        ReviewDto Map(ProductReview r) => ReviewMapping.ToDto(
            r,
            counts.GetValueOrDefault(r.Id),
            lovedByMe: lovedByMe.Contains(r.Id),
            mine: query.CurrentCustomerId == r.CustomerId);

        var items = page.Items.Select(Map).ToList();

        // Avaliação do próprio cliente (pode não estar na página atual).
        ReviewDto? mine = null;
        if (query.CurrentCustomerId is { } me)
        {
            var own = await _reviews.GetByProductAndCustomerAsync(query.ProductId, me, cancellationToken);
            if (own is not null)
            {
                var ownCounts = await _reviews.CountReactionsAsync(new[] { own.Id }, cancellationToken);
                var ownLoved = await _reviews.LovedReviewIdsAsync(new[] { own.Id }, me, cancellationToken);
                mine = ReviewMapping.ToDto(own, ownCounts.GetValueOrDefault(own.Id), ownLoved.Contains(own.Id), mine: true);
            }
        }

        return new ProductReviewsDto(
            items, (int)page.TotalCount, page.Page, page.PageSize, aggregate.Average, aggregate.Count, mine);
    }
}
