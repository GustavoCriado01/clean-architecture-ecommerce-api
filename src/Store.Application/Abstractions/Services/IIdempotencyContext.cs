namespace Store.Application.Abstractions.Services;

/// <summary>
/// Fornece a <c>Idempotency-Key</c> da requisição atual (header HTTP), sem acoplar
/// a Application ao ASP.NET (impl na API sobre <c>IHttpContextAccessor</c>) — ADR-040.
/// Null quando o cliente não enviou a key; nesse caso o handler usa um fallback
/// derivado do contexto (CartId/OrderId/status).
/// </summary>
public interface IIdempotencyContext
{
    string? Key { get; }
}
