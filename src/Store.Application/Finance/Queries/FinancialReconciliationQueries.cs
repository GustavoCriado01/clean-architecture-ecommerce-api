using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Finance.Dtos;
using Store.Domain.Finance;

namespace Store.Application.Finance.Queries;

// ---- Execuções (runs) -----------------------------------------------------

public sealed record SearchFinancialReconciliationRunsQuery(
    string? Provider = null,
    FinancialReconciliationStatus? Status = null,
    DateTime? From = null,
    DateTime? To = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<FinancialReconciliationRunDto>>;

internal sealed class SearchFinancialReconciliationRunsQueryHandler
    : IQueryHandler<SearchFinancialReconciliationRunsQuery, PagedResult<FinancialReconciliationRunDto>>
{
    private readonly IFinancialReconciliationRepository _repo;

    public SearchFinancialReconciliationRunsQueryHandler(IFinancialReconciliationRepository repo) => _repo = repo;

    public async Task<PagedResult<FinancialReconciliationRunDto>> HandleAsync(
        SearchFinancialReconciliationRunsQuery query, CancellationToken cancellationToken)
    {
        var filters = new FinancialReconciliationRunFilters(query.Provider, query.Status, query.From, query.To);
        var result = await _repo.SearchRunsAsync(filters, new PaginationRequest(query.Page, query.PageSize), cancellationToken);
        var dtos = result.Items.Select(FinancialReconciliationRunDto.From).ToList();
        return new PagedResult<FinancialReconciliationRunDto>(dtos, result.Page, result.PageSize, result.TotalCount);
    }
}

public sealed record GetFinancialReconciliationRunByIdQuery(Guid Id) : IQuery<FinancialReconciliationRunDto>;

internal sealed class GetFinancialReconciliationRunByIdQueryHandler
    : IQueryHandler<GetFinancialReconciliationRunByIdQuery, FinancialReconciliationRunDto>
{
    private readonly IFinancialReconciliationRepository _repo;

    public GetFinancialReconciliationRunByIdQueryHandler(IFinancialReconciliationRepository repo) => _repo = repo;

    public async Task<FinancialReconciliationRunDto> HandleAsync(
        GetFinancialReconciliationRunByIdQuery query, CancellationToken cancellationToken)
    {
        var run = await _repo.GetRunByIdAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(FinancialReconciliationRun), query.Id);
        return FinancialReconciliationRunDto.From(run);
    }
}

// ---- Itens (divergências) -------------------------------------------------

public sealed record SearchFinancialReconciliationItemsQuery(
    Guid RunId,
    FinancialDivergenceType? DivergenceType = null,
    FinancialDivergenceSeverity? Severity = null,
    FinancialReconciliationItemStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResult<FinancialReconciliationItemDto>>;

internal sealed class SearchFinancialReconciliationItemsQueryHandler
    : IQueryHandler<SearchFinancialReconciliationItemsQuery, PagedResult<FinancialReconciliationItemDto>>
{
    private readonly IFinancialReconciliationRepository _repo;

    public SearchFinancialReconciliationItemsQueryHandler(IFinancialReconciliationRepository repo) => _repo = repo;

    public async Task<PagedResult<FinancialReconciliationItemDto>> HandleAsync(
        SearchFinancialReconciliationItemsQuery query, CancellationToken cancellationToken)
    {
        var filters = new FinancialReconciliationItemFilters(
            query.RunId, query.DivergenceType, query.Severity, query.Status);
        var result = await _repo.SearchItemsAsync(filters, new PaginationRequest(query.Page, query.PageSize), cancellationToken);
        var dtos = result.Items.Select(FinancialReconciliationItemDto.From).ToList();
        return new PagedResult<FinancialReconciliationItemDto>(dtos, result.Page, result.PageSize, result.TotalCount);
    }
}

public sealed record GetFinancialReconciliationItemByIdQuery(Guid Id) : IQuery<FinancialReconciliationItemDto>;

internal sealed class GetFinancialReconciliationItemByIdQueryHandler
    : IQueryHandler<GetFinancialReconciliationItemByIdQuery, FinancialReconciliationItemDto>
{
    private readonly IFinancialReconciliationRepository _repo;

    public GetFinancialReconciliationItemByIdQueryHandler(IFinancialReconciliationRepository repo) => _repo = repo;

    public async Task<FinancialReconciliationItemDto> HandleAsync(
        GetFinancialReconciliationItemByIdQuery query, CancellationToken cancellationToken)
    {
        var item = await _repo.GetItemByIdAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(FinancialReconciliationItem), query.Id);
        return FinancialReconciliationItemDto.From(item);
    }
}
