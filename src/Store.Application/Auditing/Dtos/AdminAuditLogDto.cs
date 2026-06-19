using Store.Domain.Admin;
using Store.Domain.Auditing;

namespace Store.Application.Auditing.Dtos;

/// <summary>Resumo de um evento de auditoria para a listagem.</summary>
public sealed record AdminAuditLogSummaryDto(
    Guid Id,
    DateTime CreatedAt,
    Guid AdminUserId,
    string AdminUserName,
    AdminRole AdminRole,
    string AdminRoleLabel,
    AdminAuditAction Action,
    AuditedEntityType EntityType,
    string? EntityId,
    string? EntityDisplayName,
    string Description);

/// <summary>Detalhe completo de um evento (inclui before/after/metadata + contexto).</summary>
public sealed record AdminAuditLogDto(
    Guid Id,
    DateTime CreatedAt,
    Guid AdminUserId,
    string AdminUserName,
    string AdminUserEmail,
    AdminRole AdminRole,
    string AdminRoleLabel,
    AdminAuditAction Action,
    AuditedEntityType EntityType,
    string? EntityId,
    string? EntityDisplayName,
    string Description,
    string? BeforeJson,
    string? AfterJson,
    string? MetadataJson,
    string? IpAddress,
    string? UserAgent,
    string? CorrelationId);
