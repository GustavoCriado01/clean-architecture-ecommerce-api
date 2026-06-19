using Store.Application.Admin.Authorization;
using Store.Application.Auditing.Dtos;
using Store.Domain.Auditing;

namespace Store.Application.Auditing;

internal static class AdminAuditLogMapping
{
    public static AdminAuditLogSummaryDto ToSummary(AdminAuditLog log) => new(
        log.Id,
        log.CreatedAt,
        log.AdminUserId,
        log.AdminUserNameSnapshot,
        log.AdminRoleSnapshot,
        AdminRoleInfo.Label(log.AdminRoleSnapshot),
        log.Action,
        log.EntityType,
        log.EntityId,
        log.EntityDisplayNameSnapshot,
        log.Description);

    public static AdminAuditLogDto ToDetail(AdminAuditLog log) => new(
        log.Id,
        log.CreatedAt,
        log.AdminUserId,
        log.AdminUserNameSnapshot,
        log.AdminUserEmailSnapshot,
        log.AdminRoleSnapshot,
        AdminRoleInfo.Label(log.AdminRoleSnapshot),
        log.Action,
        log.EntityType,
        log.EntityId,
        log.EntityDisplayNameSnapshot,
        log.Description,
        log.BeforeJson,
        log.AfterJson,
        log.MetadataJson,
        log.IpAddress,
        log.UserAgent,
        log.CorrelationId);
}
