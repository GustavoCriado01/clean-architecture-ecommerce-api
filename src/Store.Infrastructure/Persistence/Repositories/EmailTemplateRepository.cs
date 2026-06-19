using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Emails;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class EmailTemplateRepository : IEmailTemplateRepository
{
    private readonly StoreDbContext _db;

    public EmailTemplateRepository(StoreDbContext db)
    {
        _db = db;
    }

    public Task<EmailTemplate?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        _db.EmailTemplates.FirstOrDefaultAsync(t => t.Key == key, cancellationToken);

    public async Task<IReadOnlyList<EmailTemplate>> ListAsync(CancellationToken cancellationToken) =>
        await _db.EmailTemplates.OrderBy(t => t.Key).ToListAsync(cancellationToken);

    public void Add(EmailTemplate template) => _db.EmailTemplates.Add(template);

    public void Update(EmailTemplate template) => _db.EmailTemplates.Update(template);
}
