using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Reviews.Queries;

/// <summary>Produtos mais bem avaliados (admin dashboard). minCount evita ranking por 1 review.</summary>
public sealed record GetTopRatedProductsQuery(int Limit = 5, int MinCount = 1)
    : IQuery<IReadOnlyList<TopRatedProductDto>>;

internal sealed class GetTopRatedProductsQueryHandler
    : IQueryHandler<GetTopRatedProductsQuery, IReadOnlyList<TopRatedProductDto>>
{
    private readonly IReviewRepository _reviews;
    private readonly IProductRepository _products;

    public GetTopRatedProductsQueryHandler(IReviewRepository reviews, IProductRepository products)
    {
        _reviews = reviews;
        _products = products;
    }

    public async Task<IReadOnlyList<TopRatedProductDto>> HandleAsync(
        GetTopRatedProductsQuery query, CancellationToken cancellationToken)
    {
        var top = await _reviews.GetTopRatedAsync(query.Limit, query.MinCount, cancellationToken);
        if (top.Count == 0) return [];

        var products = await _products.GetByIdsAsync(top.Select(t => t.ProductId).ToList(), cancellationToken);
        var byId = products.ToDictionary(p => p.Id);

        return top
            .Where(t => byId.ContainsKey(t.ProductId))
            .Select(t =>
            {
                var p = byId[t.ProductId];
                var img = p.Images.FirstOrDefault(i => i.IsMain) ?? p.Images.FirstOrDefault();
                return new TopRatedProductDto(
                    p.Id, p.Name, p.Sku.ToString(), img?.ThumbnailUrl ?? img?.Url,
                    Math.Round(t.Average, 2), t.Count);
            })
            .ToList();
    }
}
