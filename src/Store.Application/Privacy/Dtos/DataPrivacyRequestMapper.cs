using Store.Domain.Privacy;

namespace Store.Application.Privacy.Dtos;

internal static class DataPrivacyRequestMapper
{
    /// <summary>
    /// Mapeia a solicitação para DTO. <paramref name="isAnonymized"/> vem do cliente
    /// quando disponível (detalhe); na listagem deriva de Completed (anonimização
    /// acontece na conclusão), evitando N+1.
    /// </summary>
    public static DataPrivacyRequestDto ToDto(this DataPrivacyRequest r, bool? isAnonymized = null) =>
        new(
            r.Id,
            r.CustomerId,
            r.Type.ToString(),
            r.Status.ToString(),
            r.RequestedAt,
            r.ProcessedAt,
            r.ProcessedByAdminUserId,
            r.RejectionReason,
            r.Notes,
            r.CustomerNameSnapshot,
            r.CustomerEmailSnapshot,
            isAnonymized ?? (r.Status == DataPrivacyRequestStatus.Completed),
            r.CreatedAt,
            r.UpdatedAt);
}
