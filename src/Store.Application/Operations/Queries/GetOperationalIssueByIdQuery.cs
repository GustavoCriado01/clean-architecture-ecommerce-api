using Mapster;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Operations.Dtos;
using Store.Domain.Operations;

namespace Store.Application.Operations.Queries;

public sealed record GetOperationalIssueByIdQuery(Guid IssueId) : IQuery<OperationalIssueDto>;

internal sealed class GetOperationalIssueByIdQueryHandler
    : IQueryHandler<GetOperationalIssueByIdQuery, OperationalIssueDto>
{
    private readonly IOperationalIssueRepository _issues;

    public GetOperationalIssueByIdQueryHandler(IOperationalIssueRepository issues)
    {
        _issues = issues;
    }

    public async Task<OperationalIssueDto> HandleAsync(
        GetOperationalIssueByIdQuery query, CancellationToken cancellationToken)
    {
        var issue = await _issues.GetByIdAsync(query.IssueId, cancellationToken)
            ?? throw new NotFoundException(nameof(OrderOperationalIssue), query.IssueId);

        return issue.Adapt<OperationalIssueDto>();
    }
}
