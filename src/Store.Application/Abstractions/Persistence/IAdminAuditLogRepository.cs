using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Abstractions.Persistence;

/// <summary>
/// Trilha de auditoria IMUTÁVEL: apenas <see cref="Add"/> + leitura. Sem
/// Update/Delete — qualquer correção gera um NOVO evento.
/// </summary>
public interface IAdminAuditLogRepository
{
    void Add(AdminAuditLog log);

    Task<AdminAuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<AdminAuditLog>> SearchAsync(
        AuditLogFilter filter,
        PaginationRequest pagination,
        CancellationToken cancellationToken);
}

/// <summary>Filtros de consulta da trilha de auditoria (todos opcionais).</summary>
public sealed record AuditLogFilter(
    Guid? AdminUserId = null,
    AdminAuditAction? Action = null,
    AuditedEntityType? EntityType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Search = null);
