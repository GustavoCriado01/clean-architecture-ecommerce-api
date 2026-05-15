using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Categories.Dtos;

namespace Store.Application.Categories.Queries;

public sealed record ListCategoriesQuery(bool? ActiveOnly = null) : IQuery<IReadOnlyList<CategoryDto>>;

internal sealed class ListCategoriesQueryHandler : IQueryHandler<ListCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    private readonly ICategoryRepository _categories;

    public ListCategoriesQueryHandler(ICategoryRepository categories)
    {
        _categories = categories;
    }

    public async Task<IReadOnlyList<CategoryDto>> HandleAsync(ListCategoriesQuery query, CancellationToken cancellationToken)
    {
        var categories = await _categories.ListAsync(query.ActiveOnly, cancellationToken);
        return categories.Select(c => c.Adapt<CategoryDto>()).ToList();
    }
}
