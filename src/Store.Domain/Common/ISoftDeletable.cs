namespace Store.Domain.Common;

/// <summary>
/// Contrato de delete lógico (ADR-038). Distinto de <c>IsActive</c> (pausar/reativar):
/// <c>IsDeleted</c> remove o registro da operação ativa, mas o preserva no banco
/// para histórico, pedidos, snapshots, auditoria e relatórios.
///
/// A implementação fica em cada agregado (campos escalares próprios) — não há
/// owned value object, para manter índices simples e evitar o compartilhamento
/// indevido de instâncias owned no EF. A filtragem é sempre explícita nas queries
/// (não usamos Global Query Filter — ver ADR-038).
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTime? DeletedAt { get; }
    Guid? DeletedByAdminUserId { get; }
    string? DeleteReason { get; }
}
