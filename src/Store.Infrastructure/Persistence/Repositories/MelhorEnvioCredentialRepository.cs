using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Shipping;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class MelhorEnvioCredentialRepository : IMelhorEnvioCredentialRepository
{
    private readonly StoreDbContext _db;

    public MelhorEnvioCredentialRepository(StoreDbContext db) => _db = db;

    public Task<MelhorEnvioCredential?> GetAsync(CancellationToken cancellationToken) =>
        _db.MelhorEnvioCredentials.FirstOrDefaultAsync(cancellationToken);

    public void Add(MelhorEnvioCredential credential) => _db.MelhorEnvioCredentials.Add(credential);

    public void Update(MelhorEnvioCredential credential) => _db.MelhorEnvioCredentials.Update(credential);

    public void Remove(MelhorEnvioCredential credential) => _db.MelhorEnvioCredentials.Remove(credential);
}
