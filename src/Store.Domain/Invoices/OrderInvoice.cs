using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Invoices;

/// <summary>
/// Nota fiscal de um pedido. Inicialmente gerida manualmente pelo admin (CRUD +
/// upload de PDF/XML para o object storage), mas modelada como agregado próprio
/// para permitir futura integração com emissores automáticos de NF-e.
///
/// Regra: 1 pedido → 1 nota fiscal (índice único filtrado por não-excluídas).
/// Exclusão é lógica (<see cref="IsDeleted"/>).
/// </summary>
public sealed class OrderInvoice : AggregateRoot
{
    public Guid OrderId { get; private set; }
    public string InvoiceNumber { get; private set; } = null!;
    public string InvoiceKey { get; private set; } = null!;

    // Arquivo principal (PDF). Armazenado no provider atual (Cloudflare R2).
    public string? InvoiceFileUrl { get; private set; }
    public string? InvoiceStorageKey { get; private set; }

    // XML opcional, armazenado separadamente.
    public string? InvoiceXmlUrl { get; private set; }
    public string? InvoiceXmlStorageKey { get; private set; }

    public bool IsCancelled { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public Guid? UploadedByUserId { get; private set; }

    // Exclusão lógica.
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private OrderInvoice() { }

    public static OrderInvoice Create(
        Guid orderId,
        string invoiceNumber,
        string invoiceKey,
        Guid? uploadedByUserId,
        DateTime now,
        bool isCancelled = false)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        ValidateNumber(invoiceNumber);
        ValidateKey(invoiceKey);

        var invoice = new OrderInvoice
        {
            OrderId = orderId,
            InvoiceNumber = invoiceNumber.Trim(),
            InvoiceKey = invoiceKey.Trim(),
            UploadedByUserId = uploadedByUserId,
            CreatedAt = now,
            UpdatedAt = now,
            IsCancelled = isCancelled,
            CancelledAt = isCancelled ? now : null,
        };
        return invoice;
    }

    public void UpdateDetails(string invoiceNumber, string invoiceKey, DateTime now)
    {
        ValidateNumber(invoiceNumber);
        ValidateKey(invoiceKey);
        InvoiceNumber = invoiceNumber.Trim();
        InvoiceKey = invoiceKey.Trim();
        UpdatedAt = now;
    }

    public void SetFile(string url, string storageKey, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new DomainException("URL do arquivo é obrigatória.");
        if (string.IsNullOrWhiteSpace(storageKey)) throw new DomainException("Storage key é obrigatória.");
        InvoiceFileUrl = url;
        InvoiceStorageKey = storageKey;
        UpdatedAt = now;
    }

    public void SetXml(string url, string storageKey, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new DomainException("URL do XML é obrigatória.");
        if (string.IsNullOrWhiteSpace(storageKey)) throw new DomainException("Storage key do XML é obrigatória.");
        InvoiceXmlUrl = url;
        InvoiceXmlStorageKey = storageKey;
        UpdatedAt = now;
    }

    /// <summary>
    /// Ajusta o flag de cancelamento. Ao passar de ativa → cancelada, emite o
    /// evento de domínio (timeline + e-mail). Idempotente.
    /// </summary>
    public void ApplyCancelledFlag(bool cancelled, DateTime now)
    {
        if (cancelled == IsCancelled) return;

        IsCancelled = cancelled;
        UpdatedAt = now;
        if (cancelled)
        {
            CancelledAt = now;
            Raise(new OrderInvoiceCancelledDomainEvent(OrderId, InvoiceNumber));
        }
        else
        {
            CancelledAt = null;
        }
    }

    public void SoftDelete(DateTime now)
    {
        if (IsDeleted) return;
        IsDeleted = true;
        DeletedAt = now;
        UpdatedAt = now;
    }

    private static void ValidateNumber(string invoiceNumber)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
            throw new DomainException("Número da nota fiscal é obrigatório.");
        if (invoiceNumber.Trim().Length > 60)
            throw new DomainException("Número da nota fiscal é muito longo.");
    }

    private static void ValidateKey(string invoiceKey)
    {
        if (string.IsNullOrWhiteSpace(invoiceKey))
            throw new DomainException("Chave da nota fiscal é obrigatória.");
        if (invoiceKey.Trim().Length > 100)
            throw new DomainException("Chave da nota fiscal é muito longa.");
    }
}
