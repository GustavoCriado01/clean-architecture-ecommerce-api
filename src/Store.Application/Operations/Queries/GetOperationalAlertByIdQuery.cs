using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Common;
using Store.Application.Operations.Dtos;
using Store.Domain.Operations;

namespace Store.Application.Operations.Queries;

public sealed record GetOperationalAlertByIdQuery(Guid Id) : IQuery<OperationalAlertDto>;

internal sealed class GetOperationalAlertByIdQueryHandler
    : IQueryHandler<GetOperationalAlertByIdQuery, OperationalAlertDto>
{
    private readonly IOperationalAlertRepository _alerts;

    public GetOperationalAlertByIdQueryHandler(IOperationalAlertRepository alerts)
    {
        _alerts = alerts;
    }

    public async Task<OperationalAlertDto> HandleAsync(GetOperationalAlertByIdQuery query, CancellationToken cancellationToken)
    {
        var alert = await _alerts.GetByIdAsync(query.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(OperationalAlert), query.Id);
        return OperationalAlertDto.From(alert);
    }
}
