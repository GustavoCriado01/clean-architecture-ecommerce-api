using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;

namespace Store.Application.Reviews.Queries;

/// <summary>Fila de moderação (admin): avaliações mais recentes, com nome do produto.</summary>
public sealed record GetRecentReviewsQuery(int Page = 1, int PageSize = 20) : IQuery<AdminReviewsPageDto>;

internal sealed class GetRecentReviewsQueryHandler : IQueryHandler<GetRecentReviewsQuery, AdminReviewsPageDto>
{
    private readonly IReviewRepository _reviews;
    private readonly IProductRepository _products;

    public GetRecentReviewsQueryHandler(IReviewRepository reviews, IProductRepository products)
    {
        _reviews = reviews;
        _products = products;
    }

    public async Task<AdminReviewsPageDto> HandleAsync(GetRecentReviewsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var page = await _reviews.ListRecentAsync(pagination, cancellationToken);

        var ids = page.Items.Select(r => r.Id).ToList();
        var counts = await _reviews.CountReactionsAsync(ids, cancellationToken);

        var productIds = page.Items.Select(r => r.ProductId).Distinct().ToList();
        var products = await _products.GetByIdsAsync(productIds, cancellationToken);
        var names = products.ToDictionary(p => p.Id, p => p.Name);

        var items = page.Items.Select(r => new AdminReviewDto(
            r.Id, r.ProductId, names.GetValueOrDefault(r.ProductId, "—"),
            r.CustomerName, r.Rating, r.Comment, r.CreatedAt,
            r.AdminReply, r.AdminLoved, r.AdminResolved,
            counts.GetValueOrDefault(r.Id))).ToList();

        return new AdminReviewsPageDto(items, (int)page.TotalCount, page.Page, page.PageSize);
    }
}
