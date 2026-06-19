using FluentValidation;
using Mapster;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Application.Invoices.Dtos;
using Store.Domain.Invoices;

namespace Store.Application.Invoices.Commands;

public sealed record UpdateOrderInvoiceCommand(
    Guid InvoiceId,
    string InvoiceNumber,
    string InvoiceKey,
    bool IsCancelled,
    Stream? PdfContent = null,
    string? PdfContentType = null,
    Stream? XmlContent = null,
    string? XmlContentType = null) : ICommand<OrderInvoiceDto>;

internal sealed class UpdateOrderInvoiceCommandValidator : AbstractValidator<UpdateOrderInvoiceCommand>
{
    public UpdateOrderInvoiceCommandValidator(IOptions<StorageUploadOptions> options)
    {
        var maxBytes = options.Value.MaxUploadSizeBytes;

        RuleFor(x => x.InvoiceId).NotEmpty();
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

internal sealed class UpdateOrderInvoiceCommandHandler : ICommandHandler<UpdateOrderInvoiceCommand, OrderInvoiceDto>
{
    private readonly IOrderInvoiceRepository _invoices;
    private readonly IFileStorageProvider _storage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpdateOrderInvoiceCommand> _validator;

    public UpdateOrderInvoiceCommandHandler(
        IOrderInvoiceRepository invoices,
        IFileStorageProvider storage,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IValidator<UpdateOrderInvoiceCommand> validator)
    {
        _invoices = invoices;
        _storage = storage;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _validator = validator;
    }

    public async Task<OrderInvoiceDto> HandleAsync(UpdateOrderInvoiceCommand command, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(command, cancellationToken);

        var invoice = await _invoices.GetByIdAsync(command.InvoiceId, cancellationToken);
        if (invoice is null || invoice.IsDeleted)
            throw new NotFoundException(nameof(OrderInvoice), command.InvoiceId);

        var now = _clock.UtcNow;
        invoice.UpdateDetails(command.InvoiceNumber, command.InvoiceKey, now);

        if (command.PdfContent is not null)
            await InvoiceUploads.UploadPdfAsync(invoice, command.PdfContent, command.PdfContentType!, _storage, now, cancellationToken);
        if (command.XmlContent is not null)
            await InvoiceUploads.UploadXmlAsync(invoice, command.XmlContent, command.XmlContentType!, _storage, now, cancellationToken);

        // Pode emitir OrderInvoiceCancelledDomainEvent (timeline + e-mail).
        invoice.ApplyCancelledFlag(command.IsCancelled, now);

        _invoices.Update(invoice);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return invoice.Adapt<OrderInvoiceDto>();
    }
}
