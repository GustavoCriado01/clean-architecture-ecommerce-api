using Store.Domain.Admin;

namespace Store.Application.Auditing.Dtos;

public sealed record AdminAccessLogDto(
    Guid Id,
    AdminAccessEvent Event,
    Guid? AdminUserId,
    string? EmailAttempted,
    string? IpAddress,
    string? UserAgent,
    string? ReasonCode,
    string? Path,
    string? CorrelationId,
    DateTime CreatedAt)
{
    public static AdminAccessLogDto From(AdminAccessLog log) => new(
        log.Id,
        log.Event,
        log.AdminUserId,
        log.EmailAttempted,
        log.IpAddress,
        log.UserAgent,
        log.ReasonCode,
        log.Path,
        log.CorrelationId,
        log.CreatedAt);
}
