using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Operations.Dtos;
using Store.Domain.Operations;

namespace Store.Application.Operations.Queries;

public sealed record SearchOperationalAlertsQuery(
    OperationalAlertStatus? Status = null,
    OperationalAlertSeverity? Severity = null,
    OperationalAlertType? Type = null,
    string? Source = null,
    string? EntityType = null,
    string? EntityId = null,
    Guid? OrderId = null,
    string? ProviderName = null,
    string? JobName = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<OperationalAlertDto>>;

internal sealed class SearchOperationalAlertsQueryHandler
    : IQueryHandler<SearchOperationalAlertsQuery, PagedResult<OperationalAlertDto>>
{
    private readonly IOperationalAlertRepository _alerts;

    public SearchOperationalAlertsQueryHandler(IOperationalAlertRepository alerts)
    {
        _alerts = alerts;
    }

    public async Task<PagedResult<OperationalAlertDto>> HandleAsync(
        SearchOperationalAlertsQuery query, CancellationToken cancellationToken)
    {
        var filters = new OperationalAlertFilters(
            query.Status, query.Severity, query.Type, query.Source, query.EntityType, query.EntityId,
            query.OrderId, query.ProviderName, query.JobName, query.From, query.To, query.Search);
        var pagination = new PaginationRequest(query.Page, query.PageSize);
        var result = await _alerts.SearchAsync(filters, pagination, cancellationToken);

        var dtos = result.Items.Select(OperationalAlertDto.From).ToList();
        return new PagedResult<OperationalAlertDto>(dtos, result.Page, result.PageSize, result.TotalCount);
    }
}
