using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Observability;
using Store.Application.Abstractions.Services;
using Store.Domain.Admin;

namespace Store.Worker;

// O Worker não tem HttpContext: fornece implementações "de sistema" dos contextos que,
// na API, vêm do IHttpContextAccessor. Sem elas o container não resolve AdminAuditLogger
// e o host falha na validação de DI (Development). Não há ator admin em jobs (IsAdmin=false,
// não se audita ação administrativa); o correlationId vem do CorrelationJobFilter (ADR-049),
// permitindo cruzar registros operacionais criados por jobs com os logs.

/// <summary>Ator administrativo em processos de sistema (Worker): nenhum (IsAdmin=false).</summary>
internal sealed class SystemAdminAuditContext : IAdminAuditContext
{
    private readonly ICorrelationContext _correlation;
    public SystemAdminAuditContext(ICorrelationContext correlation) => _correlation = correlation;

    public bool IsAdmin => false;
    public Guid? AdminUserId => null;
    public string? Name => "system";
    public string? Email => null;
    public AdminRole? Role => null;
    public string? IpAddress => null;
    public string? UserAgent => "worker";
    public string? CorrelationId => _correlation.HasValue ? _correlation.CorrelationId : null;
}

/// <summary>Contexto de acesso em processos de sistema (Worker): sem IP/path; correlationId do job.</summary>
internal sealed class SystemAdminAccessContext : IAdminAccessContext
{
    private readonly ICorrelationContext _correlation;
    public SystemAdminAccessContext(ICorrelationContext correlation) => _correlation = correlation;

    public string? IpAddress => null;
    public string? UserAgent => "worker";
    public string? Path => null;
    public string? CorrelationId => _correlation.HasValue ? _correlation.CorrelationId : null;
}

/// <summary>Idempotency-Key em processos de sistema: nenhuma (handlers usam fallback derivado).</summary>
internal sealed class SystemIdempotencyContext : IIdempotencyContext
{
    public string? Key => null;
}
