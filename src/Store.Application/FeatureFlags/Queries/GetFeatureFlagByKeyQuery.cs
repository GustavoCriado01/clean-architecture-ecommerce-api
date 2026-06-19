using Store.Application.Abstractions.Messaging;
using Store.Application.Common;
using Store.Application.FeatureFlags.Dtos;
using Store.Domain.Configuration;

namespace Store.Application.FeatureFlags.Queries;

public sealed record GetFeatureFlagByKeyQuery(string Key) : IQuery<FeatureFlagDto>;

internal sealed class GetFeatureFlagByKeyQueryHandler : IQueryHandler<GetFeatureFlagByKeyQuery, FeatureFlagDto>
{
    private readonly IFeatureFlagService _service;

    public GetFeatureFlagByKeyQueryHandler(IFeatureFlagService service) => _service = service;

    public async Task<FeatureFlagDto> HandleAsync(GetFeatureFlagByKeyQuery query, CancellationToken cancellationToken)
    {
        return await _service.GetAsync(query.Key, cancellationToken)
            ?? throw new NotFoundException(nameof(FeatureFlag), query.Key);
    }
}
