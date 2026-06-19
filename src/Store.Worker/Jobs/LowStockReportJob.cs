using Store.Application.Reports;

namespace Store.Worker.Jobs;

/// <summary>
/// Wrapper para o Hangfire chamar o <see cref="ILowStockReportService"/>.
/// Mantemos o tipo no Worker porque o Hangfire serializa a expressão por
/// nome do tipo concreto.
/// </summary>
public sealed class LowStockReportJob
{
    private readonly ILowStockReportService _service;

    public LowStockReportJob(ILowStockReportService service)
    {
        _service = service;
    }

    public Task RunAsync(int threshold, CancellationToken cancellationToken) =>
        _service.RunAsync(threshold, cancellationToken);
}
