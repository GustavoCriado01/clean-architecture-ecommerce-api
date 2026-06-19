using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Notifications;

namespace Store.Infrastructure.Email;

/// <summary>
/// Marca efetiva = configuração persistida (admin) sobreposta aos defaults de
/// ambiente (<see cref="StoreBrandingOptions"/>), campo a campo. Campos não
/// preenchidos no banco herdam o default de ambiente; o composer aplica os
/// fallbacks neutros finais.
/// </summary>
internal sealed class StoreBrandingProvider : IStoreBrandingProvider
{
    private readonly IStoreSettingsRepository _settings;
    private readonly IOptions<StoreBrandingOptions> _defaults;

    public StoreBrandingProvider(IStoreSettingsRepository settings, IOptions<StoreBrandingOptions> defaults)
    {
        _settings = settings;
        _defaults = defaults;
    }

    public async Task<StoreBrandingOptions> GetEffectiveAsync(CancellationToken cancellationToken)
    {
        var d = _defaults.Value;
        var s = await _settings.GetAsync(cancellationToken);
        if (s is null) return d;

        return new StoreBrandingOptions
        {
            StoreName = s.StoreName ?? d.StoreName,
            LogoUrl = s.LogoUrl ?? d.LogoUrl,
            PrimaryColor = s.PrimaryColor ?? d.PrimaryColor,
            SecondaryColor = s.SecondaryColor ?? d.SecondaryColor,
            SupportEmail = s.SupportEmail ?? d.SupportEmail,
            SupportPhone = s.SupportPhone ?? d.SupportPhone,
            WebsiteUrl = s.WebsiteUrl ?? d.WebsiteUrl,
        };
    }
}
