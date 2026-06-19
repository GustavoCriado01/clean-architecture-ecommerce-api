using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Products.Dtos;
using Store.Domain.Products;

namespace Store.Application.Products.Queries;

public sealed record ListProductImagesQuery(Guid ProductId) : IQuery<IReadOnlyList<ProductImageDto>>;

internal sealed class ListProductImagesQueryHandler
    : IQueryHandler<ListProductImagesQuery, IReadOnlyList<ProductImageDto>>
{
    private readonly IProductRepository _products;

    public ListProductImagesQueryHandler(IProductRepository products)
    {
        _products = products;
    }

    public async Task<IReadOnlyList<ProductImageDto>> HandleAsync(
        ListProductImagesQuery query,
        CancellationToken cancellationToken)
    {
        var product = await _products.GetByIdAsync(query.ProductId, cancellationToken)
            ?? throw new NotFoundException(nameof(Product), query.ProductId);

        return product.Images
            .OrderBy(i => i.SortOrder)
            .Select(i => i.Adapt<ProductImageDto>())
            .ToList();
    }
}
