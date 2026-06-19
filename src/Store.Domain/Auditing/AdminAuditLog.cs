using Store.Domain.Admin;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Auditing;

/// <summary>
/// Trilha de auditoria IMUTÁVEL de ações administrativas. Cada linha registra
/// QUEM (snapshots de nome/email/role do admin no momento), O QUE
/// (<see cref="AdminAuditAction"/>), SOBRE O QUê (<see cref="AuditedEntityType"/> +
/// id/display snapshot), uma descrição legível e, opcionalmente, before/after e
/// metadados em JSON, além do contexto da requisição (IP, user-agent, correlation).
///
/// Conceito distinto do <see cref="Store.Domain.Inventory.InventoryMovement"/>:
/// aquele é o livro-razão do estoque; este é a trilha de ações administrativas.
///
/// Sem mutação nem exclusão — apenas criação e leitura. Não armazena dados
/// sensíveis (senha/hash/token/segredo/cartão).
/// </summary>
public sealed class AdminAuditLog : Entity
{
    public DateTime CreatedAt { get; private set; }

    public Guid AdminUserId { get; private set; }
    public string AdminUserNameSnapshot { get; private set; } = null!;
    public string AdminUserEmailSnapshot { get; private set; } = null!;
    public AdminRole AdminRoleSnapshot { get; private set; }

    public AdminAuditAction Action { get; private set; }
    public AuditedEntityType EntityType { get; private set; }
    public string? EntityId { get; private set; }
    public string? EntityDisplayNameSnapshot { get; private set; }

    public string Description { get; private set; } = null!;

    public string? BeforeJson { get; private set; }
    public string? AfterJson { get; private set; }
    public string? MetadataJson { get; private set; }

    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public string? CorrelationId { get; private set; }

    private AdminAuditLog() { }

    public AdminAuditLog(
        Guid adminUserId,
        string adminUserNameSnapshot,
        string adminUserEmailSnapshot,
        AdminRole adminRoleSnapshot,
        AdminAuditAction action,
        AuditedEntityType entityType,
        string? entityId,
        string? entityDisplayNameSnapshot,
        string description,
        string? beforeJson = null,
        string? afterJson = null,
        string? metadataJson = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? correlationId = null,
        DateTime? now = null)
    {
        if (adminUserId == Guid.Empty)
            throw new DomainException("AdminUserId é obrigatório no log de auditoria.");
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("Descrição é obrigatória no log de auditoria.");

        AdminUserId = adminUserId;
        AdminUserNameSnapshot = string.IsNullOrWhiteSpace(adminUserNameSnapshot) ? "(desconhecido)" : adminUserNameSnapshot.Trim();
        AdminUserEmailSnapshot = adminUserEmailSnapshot?.Trim() ?? string.Empty;
        AdminRoleSnapshot = adminRoleSnapshot;
        Action = action;
        EntityType = entityType;
        EntityId = Truncate(entityId, 200);
        EntityDisplayNameSnapshot = Truncate(entityDisplayNameSnapshot, 400);
        Description = description.Trim();
        BeforeJson = beforeJson;
        AfterJson = afterJson;
        MetadataJson = metadataJson;
        IpAddress = Truncate(ipAddress, 45);
        UserAgent = Truncate(userAgent, 512);
        CorrelationId = Truncate(correlationId, 64);
        CreatedAt = now ?? DateTime.UtcNow;
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Length <= max ? value : value[..max];
    }
}
