using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Operations.Dtos;
using Store.Domain.Operations;

namespace Store.Application.Operations.Queries;

public sealed record SearchOperationalIssuesQuery(
    OperationalIssueStatus? Status = null,
    OperationalIssueType? Type = null,
    OperationalIssueSeverity? Severity = null,
    Guid? OrderId = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<OperationalIssueDto>>;

internal sealed class SearchOperationalIssuesQueryHandler
    : IQueryHandler<SearchOperationalIssuesQuery, PagedResult<OperationalIssueDto>>
{
    private readonly IOperationalIssueRepository _issues;

    public SearchOperationalIssuesQueryHandler(IOperationalIssueRepository issues)
    {
        _issues = issues;
    }

    public async Task<PagedResult<OperationalIssueDto>> HandleAsync(
        SearchOperationalIssuesQuery query, CancellationToken cancellationToken)
    {
        var filters = new OperationalIssueFilters(query.Status, query.Type, query.Severity, query.OrderId);
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _issues.SearchAsync(filters, pagination, cancellationToken);

        return new PagedResult<OperationalIssueDto>(
            result.Items.Select(i => i.Adapt<OperationalIssueDto>()).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }
}
