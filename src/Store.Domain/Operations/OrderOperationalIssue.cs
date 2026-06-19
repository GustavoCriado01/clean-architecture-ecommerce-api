using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Operations;

/// <summary>
/// Registro de uma INCONSISTÊNCIA OPERACIONAL do fluxo de pedido/pagamento/frete
/// (ADR-034). É a fila de trabalho da operação: o sistema cria uma issue quando o
/// fluxo automático encontra um estado que não consegue resolver com segurança
/// (pagamento aprovado tardiamente, frete falho após pagamento, estorno falho,
/// transição inválida vinda de webhook, pedido preso, provider fora do ar).
///
/// Distinto de:
///   - <see cref="Store.Domain.Auditing.AdminAuditLog"/> — registra a AÇÃO de um admin;
///   - <see cref="Store.Domain.Inventory.InventoryMovement"/> — registra MOVIMENTO de estoque.
///
/// Uma issue pode ser resolvida automaticamente (compensação bem-sucedida) ou
/// manualmente por um admin autorizado.
/// </summary>
public sealed class OrderOperationalIssue : AggregateRoot
{
    public Guid OrderId { get; private set; }
    public Guid? PaymentId { get; private set; }
    public Guid? ShipmentId { get; private set; }

    public OperationalIssueType IssueType { get; private set; }
    public OperationalIssueStatus Status { get; private set; }
    public OperationalIssueSeverity Severity { get; private set; }

    public string Description { get; private set; } = null!;
    public string? Resolution { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public Guid? ResolvedByAdminUserId { get; private set; }

    public string? CorrelationId { get; private set; }
    public string? MetadataJson { get; private set; }
    public string? LastError { get; private set; }
    public int RetryCount { get; private set; }

    private OrderOperationalIssue() { }

    /// <summary>Abre uma nova issue operacional em estado <see cref="OperationalIssueStatus.Open"/>.</summary>
    public static OrderOperationalIssue Open(
        Guid orderId,
        OperationalIssueType issueType,
        OperationalIssueSeverity severity,
        string description,
        DateTime now,
        Guid? paymentId = null,
        Guid? shipmentId = null,
        string? correlationId = null,
        string? metadataJson = null)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Descrição é obrigatória.");

        return new OrderOperationalIssue
        {
            OrderId = orderId,
            PaymentId = paymentId,
            ShipmentId = shipmentId,
            IssueType = issueType,
            Severity = severity,
            Status = OperationalIssueStatus.Open,
            Description = description.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
            CorrelationId = correlationId?.Trim(),
            MetadataJson = metadataJson,
            RetryCount = 0,
        };
    }

    public void AttachPayment(Guid paymentId, DateTime now)
    {
        PaymentId = paymentId;
        Touch(now);
    }

    public void AttachShipment(Guid shipmentId, DateTime now)
    {
        ShipmentId = shipmentId;
        Touch(now);
    }

    public void MarkInProgress(DateTime now)
    {
        EnsureOpenOrInProgress();
        Status = OperationalIssueStatus.InProgress;
        Touch(now);
    }

    /// <summary>Resolve a issue. <paramref name="adminUserId"/> nulo = resolução automática do sistema.</summary>
    public void Resolve(string resolution, DateTime now, Guid? adminUserId = null)
    {
        if (IsTerminal())
            throw new DomainException($"Issue já está em estado terminal ({Status}).");
        if (string.IsNullOrWhiteSpace(resolution))
            throw new DomainException("Resolução é obrigatória.");

        Status = OperationalIssueStatus.Resolved;
        Resolution = resolution.Trim();
        ResolvedByAdminUserId = adminUserId;
        ResolvedAt = now;
        Touch(now);
    }

    public void Ignore(string reason, DateTime now, Guid adminUserId)
    {
        if (IsTerminal())
            throw new DomainException($"Issue já está em estado terminal ({Status}).");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Motivo é obrigatório para ignorar a issue.");

        Status = OperationalIssueStatus.Ignored;
        Resolution = reason.Trim();
        ResolvedByAdminUserId = adminUserId;
        ResolvedAt = now;
        Touch(now);
    }

    /// <summary>Marca a issue como falha definitiva (esgotou tentativas / requer revisão).</summary>
    public void Fail(string error, DateTime now)
    {
        if (IsTerminal())
            throw new DomainException($"Issue já está em estado terminal ({Status}).");
        Status = OperationalIssueStatus.Failed;
        LastError = string.IsNullOrWhiteSpace(error) ? LastError : error.Trim();
        Touch(now);
    }

    /// <summary>Registra mais uma tentativa de compensação automática (Worker).</summary>
    public void RegisterRetry(DateTime now, string? lastError = null)
    {
        RetryCount++;
        if (!string.IsNullOrWhiteSpace(lastError)) LastError = lastError.Trim();
        if (Status == OperationalIssueStatus.Open) Status = OperationalIssueStatus.InProgress;
        Touch(now);
    }

    public bool IsTerminal() =>
        Status is OperationalIssueStatus.Resolved
            or OperationalIssueStatus.Ignored
            or OperationalIssueStatus.Failed;

    private void EnsureOpenOrInProgress()
    {
        if (Status is not (OperationalIssueStatus.Open or OperationalIssueStatus.InProgress))
            throw new DomainException($"Ação inválida para uma issue em estado {Status}.");
    }

    private void Touch(DateTime now) => UpdatedAt = now;
}
