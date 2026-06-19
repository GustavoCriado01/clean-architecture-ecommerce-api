using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Auditing.Dtos;
using Store.Application.Common;
using Store.Domain.Admin;

namespace Store.Application.Auditing.Queries;

/// <summary>
/// Lista paginada dos logs de acesso administrativo (mais recentes primeiro).
/// Autorização (ViewAuditLog) é feita no endpoint.
/// </summary>
public sealed record SearchAdminAccessLogsQuery(
    AdminAccessEvent? Event = null,
    Guid? AdminUserId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<AdminAccessLogDto>>;

internal sealed class SearchAdminAccessLogsQueryHandler
    : IQueryHandler<SearchAdminAccessLogsQuery, PagedResult<AdminAccessLogDto>>
{
    private readonly IAdminAccessLogRepository _repository;

    public SearchAdminAccessLogsQueryHandler(IAdminAccessLogRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<AdminAccessLogDto>> HandleAsync(
        SearchAdminAccessLogsQuery query,
        CancellationToken cancellationToken)
    {
        var filter = new AdminAccessLogFilter(
            query.Event, query.AdminUserId, query.DateFrom, query.DateTo, query.Search);
        var pagination = new PaginationRequest(query.Page, query.PageSize);

        var result = await _repository.SearchAsync(filter, pagination, cancellationToken);

        return new PagedResult<AdminAccessLogDto>(
            result.Items.Select(AdminAccessLogDto.From).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
