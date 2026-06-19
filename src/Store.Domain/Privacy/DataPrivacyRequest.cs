using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Privacy;

/// <summary>
/// Solicitação de privacidade do cliente (LGPD, ADR-045). É a fila de trabalho do
/// Admin: o cliente pede a exclusão da conta, o Admin revisa e aprova/rejeita. A
/// anonimização efetiva acontece na aprovação (camada de aplicação).
///
/// Guarda snapshots de nome/e-mail do cliente no momento do pedido para que o Admin
/// continue identificando a solicitação mesmo DEPOIS da anonimização (quando o
/// <see cref="Store.Domain.Customers.Customer"/> não tem mais esses dados).
/// </summary>
public sealed class DataPrivacyRequest : AggregateRoot
{
    public Guid CustomerId { get; private set; }
    public DataPrivacyRequestType Type { get; private set; }
    public DataPrivacyRequestStatus Status { get; private set; }

    public DateTime RequestedAt { get; private set; }
    public Guid RequestedByCustomerId { get; private set; }

    public DateTime? ProcessedAt { get; private set; }
    public Guid? ProcessedByAdminUserId { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>Snapshot do nome/e-mail do cliente NO MOMENTO do pedido (sobrevive à anonimização).</summary>
    public string CustomerNameSnapshot { get; private set; } = null!;
    public string CustomerEmailSnapshot { get; private set; } = null!;

    public string? MetadataJson { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private DataPrivacyRequest() { }

    /// <summary>Abre uma solicitação em <see cref="DataPrivacyRequestStatus.Pending"/>.</summary>
    public static DataPrivacyRequest Open(
        Guid customerId,
        DataPrivacyRequestType type,
        string customerNameSnapshot,
        string customerEmailSnapshot,
        DateTime now,
        string? notes = null,
        string? metadataJson = null)
    {
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        if (string.IsNullOrWhiteSpace(customerNameSnapshot)) throw new DomainException("Nome do cliente é obrigatório.");
        if (string.IsNullOrWhiteSpace(customerEmailSnapshot)) throw new DomainException("E-mail do cliente é obrigatório.");

        return new DataPrivacyRequest
        {
            CustomerId = customerId,
            RequestedByCustomerId = customerId,
            Type = type,
            Status = DataPrivacyRequestStatus.Pending,
            RequestedAt = now,
            CustomerNameSnapshot = customerNameSnapshot.Trim(),
            CustomerEmailSnapshot = customerEmailSnapshot.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            MetadataJson = metadataJson,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public bool IsPending => Status == DataPrivacyRequestStatus.Pending;

    /// <summary>Cliente cancela a própria solicitação enquanto ainda pendente.</summary>
    public void Cancel(DateTime now)
    {
        EnsurePending("cancelar");
        Status = DataPrivacyRequestStatus.Cancelled;
        Touch(now);
    }

    /// <summary>Admin aprova (Pending → Approved). A anonimização é disparada na aplicação.</summary>
    public void Approve(Guid adminUserId, DateTime now, string? notes = null)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório.");
        EnsurePending("aprovar");
        Status = DataPrivacyRequestStatus.Approved;
        ProcessedByAdminUserId = adminUserId;
        ProcessedAt = now;
        if (!string.IsNullOrWhiteSpace(notes)) Notes = notes.Trim();
        Touch(now);
    }

    /// <summary>Admin rejeita (Pending → Rejected), com motivo obrigatório.</summary>
    public void Reject(Guid adminUserId, string reason, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório.");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Motivo da rejeição é obrigatório.");
        EnsurePending("rejeitar");
        Status = DataPrivacyRequestStatus.Rejected;
        ProcessedByAdminUserId = adminUserId;
        ProcessedAt = now;
        RejectionReason = reason.Trim();
        Touch(now);
    }

    /// <summary>Marca como concluída após a anonimização (Approved → Completed). Idempotente.</summary>
    public void Complete(DateTime now)
    {
        if (Status == DataPrivacyRequestStatus.Completed) return;
        if (Status != DataPrivacyRequestStatus.Approved)
            throw new DomainException($"Só é possível concluir uma solicitação aprovada (atual: {Status}).");
        Status = DataPrivacyRequestStatus.Completed;
        Touch(now);
    }

    /// <summary>Registra falha técnica na anonimização (Approved → Failed) para nova tentativa.</summary>
    public void Fail(DateTime now, string? error = null)
    {
        if (Status is DataPrivacyRequestStatus.Completed)
            throw new DomainException("Solicitação já concluída não pode falhar.");
        Status = DataPrivacyRequestStatus.Failed;
        if (!string.IsNullOrWhiteSpace(error)) Notes = error.Trim();
        Touch(now);
    }

    private void EnsurePending(string action)
    {
        if (Status != DataPrivacyRequestStatus.Pending)
            throw new DomainException($"Não é possível {action} uma solicitação no estado {Status}.");
    }

    private void Touch(DateTime now) => UpdatedAt = now;
}
