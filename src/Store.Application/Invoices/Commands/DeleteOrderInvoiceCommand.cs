using Store.Application.Abstractions.Messaging;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Invoices;

namespace Store.Application.Invoices.Commands;

/// <summary>Exclusão lógica da nota fiscal (idempotente).</summary>
public sealed record DeleteOrderInvoiceCommand(Guid InvoiceId) : ICommand;

internal sealed class DeleteOrderInvoiceCommandHandler : ICommandHandler<DeleteOrderInvoiceCommand>
{
    private readonly IOrderInvoiceRepository _invoices;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public DeleteOrderInvoiceCommandHandler(
        IOrderInvoiceRepository invoices,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _invoices = invoices;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task HandleAsync(DeleteOrderInvoiceCommand command, CancellationToken cancellationToken)
    {
        var invoice = await _invoices.GetByIdAsync(command.InvoiceId, cancellationToken);
        if (invoice is null || invoice.IsDeleted)
            throw new NotFoundException(nameof(OrderInvoice), command.InvoiceId);

        invoice.SoftDelete(_clock.UtcNow);
        _invoices.Update(invoice);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
