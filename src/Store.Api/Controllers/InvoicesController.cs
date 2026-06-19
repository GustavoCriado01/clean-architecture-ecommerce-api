using Microsoft.AspNetCore.Mvc;
using Store.Api.Auth.Authorization;
using Store.Api.Common;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Services;
using Store.Application.Admin.Authorization;
using Store.Application.Common;
using Store.Application.Invoices.Commands;
using Store.Application.Invoices.Dtos;
using Store.Application.Invoices.Queries;

namespace Store.Api.Controllers;

[ApiController]
[Route("api/invoices")]
[RequirePermission(Permission.ViewInvoices)]
public sealed class InvoicesController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;

    public InvoicesController(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<OrderInvoiceSummaryDto>>> Search(
        [FromQuery] string? invoiceNumber,
        [FromQuery] string? invoiceKey,
        [FromQuery] string? orderNumber,
        [FromQuery] string? customer,
        [FromQuery] bool? isCancelled,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] IQueryHandler<SearchOrderInvoicesQuery, PagedResult<OrderInvoiceSummaryDto>> handler,
        CancellationToken cancellationToken)
    {
        var query = new SearchOrderInvoicesQuery(
            invoiceNumber, invoiceKey, orderNumber, customer, isCancelled, dateFrom, dateTo,
            page <= 0 ? 1 : page, pageSize <= 0 ? 20 : pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.ToResponse());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderInvoiceDto>> GetById(
        Guid id,
        [FromServices] IQueryHandler<GetOrderInvoiceByIdQuery, OrderInvoiceDto> handler,
        CancellationToken cancellationToken)
    {
        var dto = await handler.HandleAsync(new GetOrderInvoiceByIdQuery(id), cancellationToken);
        return Ok(dto);
    }

    [HttpPost]
    [RequirePermission(Permission.ManageInvoices)]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<OrderInvoiceDto>> Create(
        [FromForm] CreateInvoiceForm form,
        [FromServices] ICommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto> handler,
        CancellationToken cancellationToken)
    {
        var (pdfStream, pdfType) = OpenOptional(form.Pdf);
        var (xmlStream, xmlType) = OpenOptional(form.Xml);
        try
        {
            var command = new CreateOrderInvoiceCommand(
                form.OrderId, form.InvoiceNumber, form.InvoiceKey, form.IsCancelled,
                pdfStream, pdfType, xmlStream, xmlType, _currentUser.UserId);
            var dto = await handler.HandleAsync(command, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
        }
        finally
        {
            pdfStream?.Dispose();
            xmlStream?.Dispose();
        }
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(Permission.ManageInvoices)]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<OrderInvoiceDto>> Update(
        Guid id,
        [FromForm] UpdateInvoiceForm form,
        [FromServices] ICommandHandler<UpdateOrderInvoiceCommand, OrderInvoiceDto> handler,
        CancellationToken cancellationToken)
    {
        var (pdfStream, pdfType) = OpenOptional(form.Pdf);
        var (xmlStream, xmlType) = OpenOptional(form.Xml);
        try
        {
            var command = new UpdateOrderInvoiceCommand(
                id, form.InvoiceNumber, form.InvoiceKey, form.IsCancelled,
                pdfStream, pdfType, xmlStream, xmlType);
            var dto = await handler.HandleAsync(command, cancellationToken);
            return Ok(dto);
        }
        finally
        {
            pdfStream?.Dispose();
            xmlStream?.Dispose();
        }
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(Permission.ManageInvoices)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromServices] ICommandHandler<DeleteOrderInvoiceCommand> handler,
        CancellationToken cancellationToken)
    {
        await handler.HandleAsync(new DeleteOrderInvoiceCommand(id), cancellationToken);
        return NoContent();
    }

    private static (Stream?, string?) OpenOptional(IFormFile? file) =>
        file is null || file.Length == 0 ? (null, null) : (file.OpenReadStream(), file.ContentType);
}

public sealed class CreateInvoiceForm
{
    public Guid OrderId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceKey { get; set; } = string.Empty;
    public bool IsCancelled { get; set; }
    public IFormFile? Pdf { get; set; }
    public IFormFile? Xml { get; set; }
}

public sealed class UpdateInvoiceForm
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceKey { get; set; } = string.Empty;
    public bool IsCancelled { get; set; }
    public IFormFile? Pdf { get; set; }
    public IFormFile? Xml { get; set; }
}
