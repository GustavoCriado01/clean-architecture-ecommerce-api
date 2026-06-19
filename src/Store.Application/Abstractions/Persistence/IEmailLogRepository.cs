using Store.Domain.Emails;

namespace Store.Application.Abstractions.Persistence;

public interface IEmailLogRepository
{
    Task<EmailLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// True se já existe um e-mail com a mesma chave de dedup em estado ativo
    /// (Pending/Sent) — base da deduplicação de envio (ADR-039).
    /// </summary>
    Task<bool> ExistsActiveByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken);

    void Add(EmailLog log);
    void Update(EmailLog log);
}
