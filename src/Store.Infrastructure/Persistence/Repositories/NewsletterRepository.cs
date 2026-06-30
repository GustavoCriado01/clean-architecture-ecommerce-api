using Microsoft.EntityFrameworkCore;
using Store.Application.Abstractions.Persistence;
using Store.Domain.Newsletter;

namespace Store.Infrastructure.Persistence.Repositories;

internal sealed class NewsletterRepository : INewsletterRepository
{
    private readonly StoreDbContext _db;

    public NewsletterRepository(StoreDbContext db) => _db = db;

    public Task<NewsletterSubscriber?> GetByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var key = email.Trim().ToLowerInvariant();
        return _db.NewsletterSubscribers.FirstOrDefaultAsync(s => s.Email == key, cancellationToken);
    }

    public Task<int> CountAsync(CancellationToken cancellationToken) =>
        _db.NewsletterSubscribers.CountAsync(cancellationToken);

    public void Add(NewsletterSubscriber subscriber) => _db.NewsletterSubscribers.Add(subscriber);
}
