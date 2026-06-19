using FluentValidation;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;

namespace Store.Application.Products.Queries;

public sealed record SearchProductSkusQuery(string? Term, int Limit = 10)
    : IQuery<IReadOnlyList<string>>;

internal sealed class SearchProductSkusQueryValidator : AbstractValidator<SearchProductSkusQuery>
{
    public SearchProductSkusQueryValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 50);
    }
}

internal sealed class SearchProductSkusQueryHandler
    : IQueryHandler<SearchProductSkusQuery, IReadOnlyList<string>>
{
    private readonly IProductRepository _products;
    private readonly IValidator<SearchProductSkusQuery> _validator;

    public SearchProductSkusQueryHandler(
        IProductRepository products,
        IValidator<SearchProductSkusQuery> validator)
    {
        _products = products;
        _validator = validator;
    }

    public async Task<IReadOnlyList<string>> HandleAsync(
        SearchProductSkusQuery query,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(query, cancellationToken);
        return await _products.SearchSkusAsync(query.Term, query.Limit, cancellationToken);
    }
}
