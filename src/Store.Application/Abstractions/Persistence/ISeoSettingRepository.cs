using Store.Domain.Seo;

namespace Store.Application.Abstractions.Persistence;

public interface ISeoSettingRepository
{
    Task<IReadOnlyList<SeoSetting>> ListAsync(CancellationToken cancellationToken);
    Task<SeoSetting?> GetByPageKeyAsync(string pageKey, CancellationToken cancellationToken);
    void Add(SeoSetting setting);
}
