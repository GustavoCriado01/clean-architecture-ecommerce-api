using Store.Application.Abstractions.Messaging;
using Store.Application.FeatureFlags.Dtos;

namespace Store.Application.FeatureFlags.Queries;

public sealed record ListFeatureFlagsQuery() : IQuery<IReadOnlyList<FeatureFlagDto>>;

internal sealed class ListFeatureFlagsQueryHandler : IQueryHandler<ListFeatureFlagsQuery, IReadOnlyList<FeatureFlagDto>>
{
    private readonly IFeatureFlagService _service;

    public ListFeatureFlagsQueryHandler(IFeatureFlagService service) => _service = service;

    public Task<IReadOnlyList<FeatureFlagDto>> HandleAsync(ListFeatureFlagsQuery query, CancellationToken cancellationToken) =>
        _service.ListAsync(cancellationToken);
}
