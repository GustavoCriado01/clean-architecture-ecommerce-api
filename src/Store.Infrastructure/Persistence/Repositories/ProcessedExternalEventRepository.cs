using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Operations;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class ProcessedExternalEventRepository : IProcessedExternalEventRepository
{
    private readonly StoreDbContext _db;

    public ProcessedExternalEventRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsAsync(string provider, string providerEventId, CancellationToken cancellationToken) =>
        _db.ProcessedExternalEvents.AnyAsync(
            e => e.Provider == provider && e.ProviderEventId == providerEventId, cancellationToken);

    public void Add(ProcessedExternalEvent processedEvent) => _db.ProcessedExternalEvents.Add(processedEvent);
}
