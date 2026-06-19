using Store.Domain.Admin;

namespace Store.Application.Abstractions.Auditing;

/// <summary>
/// Fornece o ator administrativo e o contexto HTTP da requisição para a auditoria,
/// sem acoplar a Application ao ASP.NET (implementação fica na API, sobre
/// <c>IHttpContextAccessor</c>). <see cref="IsAdmin"/> é false para clientes da
/// loja e para processos de sistema (Worker) — nesses casos não se audita.
/// </summary>
public interface IAdminAuditContext
{
    bool IsAdmin { get; }
    Guid? AdminUserId { get; }
    string? Name { get; }
    string? Email { get; }
    AdminRole? Role { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? CorrelationId { get; }
}
