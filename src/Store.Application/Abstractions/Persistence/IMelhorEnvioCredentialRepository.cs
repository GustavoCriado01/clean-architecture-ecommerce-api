using Store.Domain.Shipping;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Acesso à credencial OAuth do Melhor Envio (ADR-054). Conta única na v1: há no
/// máximo uma linha — <see cref="GetAsync"/> devolve-a (ou null se não conectado).
/// </summary>
public interface IMelhorEnvioCredentialRepository
{
    Task<MelhorEnvioCredential?> GetAsync(CancellationToken cancellationToken);
    void Add(MelhorEnvioCredential credential);
    void Update(MelhorEnvioCredential credential);
    void Remove(MelhorEnvioCredential credential);
}
