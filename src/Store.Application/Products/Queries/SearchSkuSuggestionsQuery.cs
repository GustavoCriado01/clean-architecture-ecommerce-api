using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Products.Dtos;

namespace Store.Application.Products.Queries;

public sealed record SearchSkuSuggestionsQuery(string? Search, int Page = 1, int PageSize = 10)
    : IQuery<PagedResult<SkuSuggestionDto>>;

internal sealed class SearchSkuSuggestionsQueryValidator
    : AbstractValidator<SearchSkuSuggestionsQuery>
{
    public SearchSkuSuggestionsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

internal sealed class SearchSkuSuggestionsQueryHandler
    : IQueryHandler<SearchSkuSuggestionsQuery, PagedResult<SkuSuggestionDto>>
{
    private readonly IProductRepository _products;
    private readonly IValidator<SearchSkuSuggestionsQuery> _validator;

    public SearchSkuSuggestionsQueryHandler(
        IProductRepository products,
        IValidator<SearchSkuSuggestionsQuery> validator)
    {
        _products = products;
        _validator = validator;
    }

    public async Task<PagedResult<SkuSuggestionDto>> HandleAsync(
        SearchSkuSuggestionsQuery query,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _products.SearchBySkuAsync(query.Search, pagination, cancellationToken);

        var items = result.Items
            .Select(p => new SkuSuggestionDto(p.Id, p.Sku.Value, p.Name, p.IsActive))
            .ToList();

        return new PagedResult<SkuSuggestionDto>(
            items, result.Page, result.PageSize, result.TotalCount);
    }
}
