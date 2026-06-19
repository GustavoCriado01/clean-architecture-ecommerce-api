using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Operations.Dtos;

namespace Store.Application.Operations.Queries;

public sealed record GetOperationalAlertSummaryQuery() : IQuery<OperationalAlertSummaryDto>;

internal sealed class GetOperationalAlertSummaryQueryHandler
    : IQueryHandler<GetOperationalAlertSummaryQuery, OperationalAlertSummaryDto>
{
    private readonly IOperationalAlertRepository _alerts;
    private readonly IDateTimeProvider _clock;

    public GetOperationalAlertSummaryQueryHandler(IOperationalAlertRepository alerts, IDateTimeProvider clock)
    {
        _alerts = alerts;
        _clock = clock;
    }

    public async Task<OperationalAlertSummaryDto> HandleAsync(
        GetOperationalAlertSummaryQuery query, CancellationToken cancellationToken)
    {
        var s = await _alerts.GetSummaryAsync(_clock.UtcNow.AddHours(-24), cancellationToken);
        return new OperationalAlertSummaryDto(s.OpenTotal, s.CriticalOpen, s.WarningOpen, s.NewLast24h);
    }
}
