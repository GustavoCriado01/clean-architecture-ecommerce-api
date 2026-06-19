using Store.Domain.Settings;

namespace Store.Application.Abstractions.Persistence;

public interface IStoreSettingsRepository
{
    /// <summary>Linha única de configuração, ou <c>null</c> se ainda não existe.</summary>
    Task<StoreSettings?> GetAsync(CancellationToken cancellationToken);

    void Add(StoreSettings settings);
}
