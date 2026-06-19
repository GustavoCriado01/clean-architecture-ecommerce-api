using FluentValidation;
using Microsoft.Extensions.Options;
using NSubstitute;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Exports;
using Store.Domain.Auditing;

namespace Store.UnitTests.Application.Exports;

public class AdminDataExportServiceTests
{
    private readonly IAdminExportQueries _queries = Substitute.For<IAdminExportQueries>();
    private readonly ICsvExportWriter _csv = Substitute.For<ICsvExportWriter>();
    private readonly IExcelExportWriter _xlsx = Substitute.For<IExcelExportWriter>();
    private readonly IAdminAuditLogger _audit = Substitute.For<IAdminAuditLogger>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private AdminExportOptions _options = new();

    private AdminDataExportService Build()
    {
        _clock.UtcNow.Returns(new DateTime(2026, 6, 18, 0, 0, 0, DateTimeKind.Utc));
        _csv.Write(Arg.Any<string[]>(), Arg.Any<IEnumerable<object?[]>>(), Arg.Any<CsvWriteOptions>())
            .Returns(new byte[] { 1, 2, 3 });
        _xlsx.Write(Arg.Any<string>(), Arg.Any<string[]>(), Arg.Any<IEnumerable<object?[]>>())
            .Returns(new byte[] { 4, 5, 6 });
        return new AdminDataExportService(_queries, _csv, _xlsx, _audit, _uow, _clock, Options.Create(_options));
    }

    private static OrderExportRow Order() => new(
        "ORD-1", DateTime.UtcNow, "Paid", "Approved", "Created", "Ana", "ana@x.com", false,
        100m, 0m, 10m, 110m, "PIX", "Fake", "ext-1", null, 2, "SP", "SP", null, false);

    [Fact]
    public async Task ExportOrders_WithoutPeriod_Throws()
    {
        var svc = Build();
        var filters = new OrderExportFilters(null, null, null, null, null);
        await FluentActions.Awaiting(() => svc.ExportOrdersAsync(filters, ExportFormat.Csv, default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ExportOrders_PeriodTooLarge_Throws()
    {
        _options = new AdminExportOptions { MaxOrderExportPeriodDays = 30 };
        var svc = Build();
        var filters = new OrderExportFilters(
            new DateTime(2024, 1, 1), new DateTime(2026, 1, 1), null, null, null);
        await FluentActions.Awaiting(() => svc.ExportOrdersAsync(filters, ExportFormat.Csv, default))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task ExportOrders_OverLimit_Throws()
    {
        _options = new AdminExportOptions { MaxRowsOrders = 2 };
        // Query devolve max+1 (3) → excede.
        _queries.QueryOrdersAsync(Arg.Any<OrderExportFilters>(), 3, Arg.Any<CancellationToken>())
            .Returns(new List<OrderExportRow> { Order(), Order(), Order() });
        var svc = Build();
        var filters = new OrderExportFilters(new DateTime(2026, 6, 1), new DateTime(2026, 6, 30), null, null, null);

        await FluentActions.Awaiting(() => svc.ExportOrdersAsync(filters, ExportFormat.Csv, default))
            .Should().ThrowAsync<ExportLimitExceededException>();
    }

    [Fact]
    public async Task ExportOrders_Csv_HappyPath_AuditsAndReturnsFile()
    {
        _queries.QueryOrdersAsync(Arg.Any<OrderExportFilters>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<OrderExportRow> { Order() });
        var svc = Build();
        var filters = new OrderExportFilters(new DateTime(2026, 6, 1), new DateTime(2026, 6, 30), null, null, null);

        var result = await svc.ExportOrdersAsync(filters, ExportFormat.Csv, default);

        result.FileName.Should().Be("pedidos_2026-06-01_2026-06-30.csv");
        result.ContentType.Should().Be("text/csv");
        result.RowCount.Should().Be(1);
        await _audit.Received(1).LogAsync(
            AdminAuditAction.DataExported, AuditedEntityType.Order, Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Any<string>(), Arg.Any<object?>(), Arg.Any<object?>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExportProducts_Xlsx_ReturnsXlsxFile()
    {
        _queries.QueryProductsAsync(Arg.Any<ProductExportFilters>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new List<ProductExportRow>
            {
                new(Guid.NewGuid(), "Prod", "SKU-1", "Cat", true, false, 10m, null, 5, 1, 4),
            });
        var svc = Build();
        var filters = new ProductExportFilters(null, null, null, SoftDeleteScope.NotDeleted, null, null);

        var result = await svc.ExportProductsAsync(filters, ExportFormat.Xlsx, default);

        result.FileName.Should().EndWith(".xlsx");
        result.ContentType.Should().Contain("spreadsheetml");
    }

    [Fact]
    public async Task Export_WhenDisabled_Throws()
    {
        _options = new AdminExportOptions { Enabled = false };
        var svc = Build();
        var filters = new ProductExportFilters(null, null, null, SoftDeleteScope.NotDeleted, null, null);
        await FluentActions.Awaiting(() => svc.ExportProductsAsync(filters, ExportFormat.Csv, default))
            .Should().ThrowAsync<ExportDisabledException>();
    }
}
