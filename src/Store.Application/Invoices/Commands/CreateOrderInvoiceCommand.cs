using FluentValidation;
using Mapster;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Invoices.Dtos;
using Store.Domain.Invoices;
using Store.Domain.Orders;

namespace Store.Application.Invoices.Commands;

public sealed record CreateOrderInvoiceCommand(
    Guid OrderId,
    string InvoiceNumber,
    string InvoiceKey,
    bool IsCancelled = false,
    Stream? PdfContent = null,
    string? PdfContentType = null,
    Stream? XmlContent = null,
    string? XmlContentType = null,
    Guid? UploadedByUserId = null) : ICommand<OrderInvoiceDto>;

internal sealed class CreateOrderInvoiceCommandValidator : AbstractValidator<CreateOrderInvoiceCommand>
{
    public CreateOrderInvoiceCommandValidator(IOptions<StorageUploadOptions> options)
    {
        var maxBytes = options.Value.MaxUploadSizeBytes;

        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.InvoiceKey).NotEmpty().MaximumLength(100);

        When(x => x.PdfContent is not null, () =>
        {
            RuleFor(x => x.PdfContentType)
                .Must(ct => ct is not null && InvoiceUploads.PdfContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Arquivo PDF inválido. Envie um application/pdf.");
            RuleFor(x => x.PdfContent!)
                .Must(s => !s.CanSeek || (s.Length > 0 && s.Length <= maxBytes))
                .WithMessage($"PDF vazio ou acima de {options.Value.MaxUploadSizeMb} MB.");
        });

        When(x => x.XmlContent is not null, () =>
        {
            RuleFor(x => x.XmlContentType)
                .Must(ct => ct is not null && InvoiceUploads.XmlContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Arquivo XML inválido.");
            RuleFor(x => x.XmlContent!)
                .Must(s => !s.CanSeek || (s.Length > 0 && s.Length <= maxBytes))
                .WithMessage($"XML vazio ou acima de {options.Value.MaxUploadSizeMb} MB.");
        });
    }
}

internal sealed class CreateOrderInvoiceCommandHandler : ICommandHandler<CreateOrderInvoiceCommand, OrderInvoiceDto>
{
    private readonly IOrderInvoiceRepository _invoices;
    private readonly IOrderRepository _orders;
    private readonly IFileStorageProvider _storage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateOrderInvoiceCommand> _validator;

    public CreateOrderInvoiceCommandHandler(
        IOrderInvoiceRepository invoices,
        IOrderRepository orders,
        IFileStorageProvider storage,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<CreateOrderInvoiceCommand> validator)
    {
        _invoices = invoices;
        _orders = orders;
        _storage = storage;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<OrderInvoiceDto> HandleAsync(CreateOrderInvoiceCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        _ = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new NotFoundException(nameof(Order), command.OrderId);

        if (await _invoices.ExistsForOrderAsync(command.OrderId, cancellationToken))
            throw new BusinessRuleException("Este pedido já possui uma nota fiscal.");

        var now = _clock.UtcNow;
        var invoice = OrderInvoice.Create(
            command.OrderId, command.InvoiceNumber, command.InvoiceKey,
            command.UploadedByUserId, now, command.IsCancelled);

        if (command.PdfContent is not null)
            await InvoiceUploads.UploadPdfAsync(invoice, command.PdfContent, command.PdfContentType!, _storage, now, cancellationToken);
        if (command.XmlContent is not null)
            await InvoiceUploads.UploadXmlAsync(invoice, command.XmlContent, command.XmlContentType!, _storage, now, cancellationToken);

        _invoices.Add(invoice);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return invoice.Adapt<OrderInvoiceDto>();
    }
}
