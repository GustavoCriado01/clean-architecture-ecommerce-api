using Store.Domain.Newsletter;

namespace Store.Application.Abstractions.Persistence;

public interface INewsletterRepository
{
    Task<NewsletterSubscriber?> GetByEmailAsync(string email, CancellationToken cancellationToken);
    Task<int> CountAsync(CancellationToken cancellationToken);
    void Add(NewsletterSubscriber subscriber);
}
