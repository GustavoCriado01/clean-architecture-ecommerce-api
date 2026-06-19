using Store.Domain.Operations;

namespace Store.Application.Abstractions.Persistence;

public interface IProcessedExternalEventRepository
{
    Task<bool> ExistsAsync(string provider, string providerEventId, CancellationToken cancellationToken);
    void Add(ProcessedExternalEvent processedEvent);
}
