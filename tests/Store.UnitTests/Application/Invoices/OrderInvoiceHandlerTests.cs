using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Invoices.Commands;
using Store.Application.Invoices.Dtos;
using Store.Application.Invoices.Queries;
using Store.Domain.Invoices;
using Store.Domain.Orders;
using Store.Domain.ValueObjects;
using Store.UnitTests.Domain;

namespace Store.UnitTests.Application.Invoices;

public sealed class OrderInvoiceHandlerTests : IDisposable
{
    private readonly ApplicationTestHost _host = new();

    public OrderInvoiceHandlerTests()
    {
        _host.Storage
            .UploadAsync(Arg.Any<FileStorageUpload>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var upload = ci.Arg<FileStorageUpload>();
                return new FileStorageResult(upload.StorageKey, $"https://cdn.example/{upload.StorageKey}", upload.ContentType, 1024);
            });
    }

    public void Dispose() => _host.Dispose();

    private Order SampleOrder()
    {
        var customer = TestFactories.SampleCustomer();
        var product = TestFactories.SampleProduct(stock: 5);
        return Order.Create("ORD-1", customer, TestFactories.SampleAddress(), new[] { (product, 1) }, new Money(10m));
    }

    [Fact]
    public async Task Create_NewInvoice_AddsAndSaves()
    {
        var order = SampleOrder();
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Invoices.ExistsForOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(false);

        var handler = _host.CommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto>();
        var dto = await handler.HandleAsync(new CreateOrderInvoiceCommand(order.Id, "NF-001", "KEY-123"), default);

        dto.InvoiceNumber.Should().Be("NF-001");
        _host.Invoices.Received(1).Add(Arg.Is<OrderInvoice>(i => i.OrderId == order.Id && i.InvoiceNumber == "NF-001"));
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_DuplicateForOrder_Throws()
    {
        var order = SampleOrder();
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Invoices.ExistsForOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(true);

        var handler = _host.CommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new CreateOrderInvoiceCommand(order.Id, "NF-1", "K"), default))
            .Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Create_OrderNotFound_Throws()
    {
        _host.Orders.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Order?)null);

        var handler = _host.CommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new CreateOrderInvoiceCommand(Guid.NewGuid(), "NF-1", "K"), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Create_WithPdf_UploadsToStorage()
    {
        var order = SampleOrder();
        _host.Orders.GetByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _host.Invoices.ExistsForOrderAsync(order.Id, Arg.Any<CancellationToken>()).Returns(false);

        using var pdf = new MemoryStream(new byte[] { 1, 2, 3 });
        var handler = _host.CommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto>();
        var dto = await handler.HandleAsync(
            new CreateOrderInvoiceCommand(order.Id, "NF-001", "KEY", PdfContent: pdf, PdfContentType: "application/pdf"),
            default);

        dto.InvoiceFileUrl.Should().NotBeNullOrEmpty();
        await _host.Storage.Received(1).UploadAsync(
            Arg.Is<FileStorageUpload>(u => u.StorageKey.StartsWith($"order-invoices/{order.Id}")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_CancellingInvoice_RaisesNothingButPersists()
    {
        var invoice = OrderInvoice.Create(Guid.NewGuid(), "NF-1", "K", null, ApplicationTestHost.FixedUtcNow);
        _host.Invoices.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);

        var handler = _host.CommandHandler<UpdateOrderInvoiceCommand, OrderInvoiceDto>();
        var dto = await handler.HandleAsync(
            new UpdateOrderInvoiceCommand(invoice.Id, "NF-2", "K2", IsCancelled: true), default);

        dto.IsCancelled.Should().BeTrue();
        dto.InvoiceNumber.Should().Be("NF-2");
        invoice.IsCancelled.Should().BeTrue();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_SoftDeletes()
    {
        var invoice = OrderInvoice.Create(Guid.NewGuid(), "NF-1", "K", null, ApplicationTestHost.FixedUtcNow);
        _host.Invoices.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);

        var handler = _host.CommandHandler<DeleteOrderInvoiceCommand>();
        await handler.HandleAsync(new DeleteOrderInvoiceCommand(invoice.Id), default);

        invoice.IsDeleted.Should().BeTrue();
        await _host.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_NotFoundOrDeleted_Throws()
    {
        _host.Invoices.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OrderInvoice?)null);
        var handler = _host.QueryHandler<GetOrderInvoiceByIdQuery, OrderInvoiceDto>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new GetOrderInvoiceByIdQuery(Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetByOrderId_ReturnsNullWhenAbsent()
    {
        _host.Invoices.GetByOrderIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OrderInvoice?)null);
        var handler = _host.QueryHandler<GetInvoiceByOrderIdQuery, OrderInvoiceDto?>();
        var dto = await handler.HandleAsync(new GetInvoiceByOrderIdQuery(Guid.NewGuid()), default);
        dto.Should().BeNull();
    }
}
