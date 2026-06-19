using Store.Domain.Configuration;

namespace Store.Application.Abstractions.Persistence;

public interface IFeatureFlagRepository
{
    void Add(FeatureFlag flag);
    void Update(FeatureFlag flag);

    Task<FeatureFlag?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<FeatureFlag>> ListAsync(CancellationToken cancellationToken);
}
