namespace Store.Application.Abstractions.Auditing;

/// <summary>
/// Contexto HTTP da requisição para os logs de acesso (IP, user-agent, path,
/// correlation id), sem acoplar a Application ao ASP.NET. Implementação na API
/// sobre <c>IHttpContextAccessor</c>. Diferente de <see cref="IAdminAuditContext"/>,
/// não depende de ator autenticado — serve a eventos de login falho/negado.
/// </summary>
public interface IAdminAccessContext
{
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? Path { get; }
    string? CorrelationId { get; }
}
