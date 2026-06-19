using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Categories.Dtos;
using Store.Application.Common;

namespace Store.Application.Categories.Queries;

public sealed record GetCategoryBySlugQuery(string Slug) : IQuery<CategoryDto>;

internal sealed class GetCategoryBySlugQueryHandler : IQueryHandler<GetCategoryBySlugQuery, CategoryDto>
{
    private readonly ICategoryRepository _categories;

    public GetCategoryBySlugQueryHandler(ICategoryRepository categories)
    {
        _categories = categories;
    }

    public async Task<CategoryDto> HandleAsync(GetCategoryBySlugQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug?.Trim().ToLowerInvariant() ?? string.Empty;
        var category = await _categories.GetBySlugAsync(slug, cancellationToken);
        // Delete lógico (ADR-038): categoria removida não aparece na Store.
        if (category is null || category.IsDeleted)
            throw new NotFoundException(nameof(Domain.Categories.Category), slug);

        return category.Adapt<CategoryDto>();
    }
}
