using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Log de acesso administrativo — append-only (<see cref="Add"/> + leitura).
/// </summary>
public interface IAdminAccessLogRepository
{
    void Add(AdminAccessLog log);

    Task<PagedResult<AdminAccessLog>> SearchAsync(
        AdminAccessLogFilter filter,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
}

/// <summary>Filtros de consulta do log de acesso (todos opcionais).</summary>
public sealed record AdminAccessLogFilter(
    AdminAccessEvent? Event = null,
    Guid? AdminUserId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Search = null);
