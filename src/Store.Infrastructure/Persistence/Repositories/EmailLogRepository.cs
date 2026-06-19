using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Emails;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class EmailLogRepository : IEmailLogRepository
{
    private readonly StoreDbContext _db;

    public EmailLogRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<EmailLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.EmailLogs.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    // Dedup (ADR-039): considera ativos os e-mails Pending/Sent com a mesma chave.
    public Task<bool> ExistsActiveByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken) =>
        _db.EmailLogs.AnyAsync(
            l => l.DedupeKey == dedupeKey
                 && (l.Status == EmailStatus.Pending || l.Status == EmailStatus.Sent),
            cancellationToken);

    public void Add(EmailLog log) => _db.EmailLogs.Add(log);

    public void Update(EmailLog log) => _db.EmailLogs.Update(log);
}
