using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Privacy.Dtos;
using Store.Domain.Privacy;

namespace Store.Application.Privacy.Queries;

/// <summary>Lista paginada de solicitações LGPD para o Admin (filtros status/tipo/período).</summary>
public sealed record SearchDataPrivacyRequestsQuery(
    DataPrivacyRequestStatus? Status,
    DataPrivacyRequestType? Type,
    DateTime? From,
    DateTime? To,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<DataPrivacyRequestDto>>;

internal sealed class SearchDataPrivacyRequestsQueryHandler
    : IQueryHandler<SearchDataPrivacyRequestsQuery, PagedResult<DataPrivacyRequestDto>>
{
    private readonly IDataPrivacyRequestRepository _requests;

    public SearchDataPrivacyRequestsQueryHandler(IDataPrivacyRequestRepository requests)
    {
        _requests = requests;
    }

    public async Task<PagedResult<DataPrivacyRequestDto>> HandleAsync(
        SearchDataPrivacyRequestsQuery query, CancellationToken cancellationToken)
    {
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var page = await _requests.SearchAsync(
            query.Status, query.Type, query.From, query.To, pagination, cancellationToken);

        return new PagedResult<DataPrivacyRequestDto>(
            page.Items.Select(r => r.ToDto()).ToList(),
            page.Page,
            page.PageSize,
            page.TotalCount);
    }
}
