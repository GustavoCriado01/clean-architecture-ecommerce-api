namespace Store.Application.Reports;

public interface ILowStockReportService
{
    Task RunAsync(int threshold, CancellationToken cancellationToken);
}

public interface ICommercialSummaryService
{
    Task RunAsync(CancellationToken cancellationToken);
}
