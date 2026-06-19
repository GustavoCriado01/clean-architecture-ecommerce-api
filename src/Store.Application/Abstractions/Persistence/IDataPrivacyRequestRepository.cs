using Store.Application.Common;
using Store.Domain.Privacy;

namespace Store.Application.Abstractions.Persistence;

public interface IDataPrivacyRequestRepository
{
    void Add(DataPrivacyRequest request);
    void Update(DataPrivacyRequest request);

    Task<DataPrivacyRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Solicitação PENDENTE do cliente (no máximo uma — índice único parcial).</summary>
    Task<DataPrivacyRequest?> GetPendingByCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Solicitação mais recente do cliente (qualquer status) — exibida em "Minha conta".</summary>
    Task<DataPrivacyRequest?> GetLatestByCustomerAsync(Guid customerId, CancellationToken cancellationToken);

    Task<PagedResult<DataPrivacyRequest>> SearchAsync(
        DataPrivacyRequestStatus? status,
        DataPrivacyRequestType? type,
        DateTime? from,
        DateTime? to,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
}
