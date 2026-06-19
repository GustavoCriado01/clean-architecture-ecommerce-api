using Store.Domain.Emails;

namespace Store.Application.Abstractions.Persistence;

public interface IEmailTemplateRepository
{
    Task<EmailTemplate?> GetByKeyAsync(string key, CancellationToken cancellationToken);
    Task<IReadOnlyList<EmailTemplate>> ListAsync(CancellationToken cancellationToken);
    void Add(EmailTemplate template);
    void Update(EmailTemplate template);
}
