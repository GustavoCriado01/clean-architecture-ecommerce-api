using Store.Domain.Auditing;

namespace Store.Application.Abstractions.Auditing;

/// <summary>
/// Registra ações administrativas na trilha de auditoria. Segue o mesmo contrato
/// do <c>IInventoryMovementService</c>: apenas ENCENA o log (adiciona ao contexto);
/// o caller comita com seu próprio <c>SaveChangesAsync</c> — assim o log entra na
/// MESMA transação da ação (se a ação falhar, o log não persiste).
///
/// No-op quando o ator não é admin (cliente/sistema) — torna seguro instrumentar
/// handlers dual-use (ex.: cancelamento de pedido por cliente vs. admin).
/// Nunca persiste dados sensíveis: <paramref name="before"/>/<paramref name="after"/>/
/// <paramref name="metadata"/> passam por um sanitizador antes da serialização.
/// </summary>
public interface IAdminAuditLogger
{
    Task LogAsync(
        AdminAuditAction action,
        AuditedEntityType entityType,
        string? entityId,
        string? entityDisplayName,
        string description,
        object? before = null,
        object? after = null,
        object? metadata = null,
        CancellationToken cancellationToken = default);
}
