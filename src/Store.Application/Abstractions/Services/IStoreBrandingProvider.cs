using Store.Application.Notifications;

namespace Store.Application.Abstractions.Services;

/// <summary>
/// Resolve a marca <b>efetiva</b> dos e-mails: sobrepõe as configurações
/// persistidas (admin) sobre os defaults de ambiente (<see cref="StoreBrandingOptions"/>),
/// campo a campo. Usado pelo Worker no momento do envio. Os fallbacks neutros
/// finais (nome/cores) são aplicados pelo composer.
/// </summary>
public interface IStoreBrandingProvider
{
    Task<StoreBrandingOptions> GetEffectiveAsync(CancellationToken cancellationToken);
}
