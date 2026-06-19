using Store.Application.Reports;

namespace Store.Worker.Jobs;

public sealed class CommercialSummaryJob
{
    private readonly ICommercialSummaryService _service;

    public CommercialSummaryJob(ICommercialSummaryService service)
    {
        _service = service;
    }

    public Task RunAsync(CancellationToken cancellationToken) => _service.RunAsync(cancellationToken);
}
