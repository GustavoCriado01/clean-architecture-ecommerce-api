using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Auditing.Dtos;
using Store.Application.Common;
using Store.Domain.Auditing;

namespace Store.Application.Auditing.Queries;

/// <summary>
/// Lista paginada da trilha de auditoria (mais recentes primeiro). Filtros e
/// paginação executam no backend. Autorização (ViewAuditLog) é feita no endpoint.
/// </summary>
public sealed record SearchAuditLogsQuery(
    Guid? AdminUserId = null,
    AdminAuditAction? Action = null,
    AuditedEntityType? EntityType = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<AdminAuditLogSummaryDto>>;

internal sealed class SearchAuditLogsQueryHandler
    : IQueryHandler<SearchAuditLogsQuery, PagedResult<AdminAuditLogSummaryDto>>
{
    private readonly IAdminAuditLogRepository _repository;

    public SearchAuditLogsQueryHandler(IAdminAuditLogRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<AdminAuditLogSummaryDto>> HandleAsync(
        SearchAuditLogsQuery query,
        CancellationToken cancellationToken)
    {
        var filter = new AuditLogFilter(
            query.AdminUserId,
            query.Action,
            query.EntityType,
            query.DateFrom,
            query.DateTo,
            query.Search);

        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _repository.SearchAsync(filter, pagination, cancellationToken);

        return new PagedResult<AdminAuditLogSummaryDto>(
            result.Items.Select(AdminAuditLogMapping.ToSummary).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
