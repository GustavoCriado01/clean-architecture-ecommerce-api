using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Categories.Dtos;
using Store.Application.Common;

namespace Store.Application.Categories.Queries;

/// <summary>
/// Listagem administrativa de categorias (ADR-038) com filtro de delete lógico.
/// Só exposta em endpoint autenticado; a Store usa <see cref="ListCategoriesQuery"/>,
/// que sempre exclui removidos.
/// </summary>
public sealed record ListCategoriesForAdminQuery(
    bool? ActiveOnly = null,
    SoftDeleteScope Scope = SoftDeleteScope.NotDeleted) : IQuery<IReadOnlyList<CategoryDto>>;

internal sealed class ListCategoriesForAdminQueryHandler
    : IQueryHandler<ListCategoriesForAdminQuery, IReadOnlyList<CategoryDto>>
{
    private readonly ICategoryRepository _categories;

    public ListCategoriesForAdminQueryHandler(ICategoryRepository categories)
    {
        _categories = categories;
    }

    public async Task<IReadOnlyList<CategoryDto>> HandleAsync(
        ListCategoriesForAdminQuery query,
        CancellationToken cancellationToken)
    {
        var categories = await _categories.ListForAdminAsync(query.ActiveOnly, query.Scope, cancellationToken);
        return categories.Select(c => c.Adapt<CategoryDto>()).ToList();
    }
}
