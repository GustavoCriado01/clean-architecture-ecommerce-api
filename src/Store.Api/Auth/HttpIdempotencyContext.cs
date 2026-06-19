using Store.Application.Abstractions.Services;

namespace Store.Api.Auth;

/// <summary>
/// Implementa <see cref="IIdempotencyContext"/> lendo o header <c>Idempotency-Key</c>
/// da requisição atual (ADR-040). Null/vazio quando ausente — o handler usa fallback
/// derivado do contexto.
/// </summary>
internal sealed class HttpIdempotencyContext : IIdempotencyContext
{
    public const string HeaderName = "Idempotency-Key";

    private readonly IHttpContextAccessor _accessor;

    public HttpIdempotencyContext(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public string? Key
    {
        get
        {
            var http = _accessor.HttpContext;
            if (http is null) return null;
            if (!http.Request.Headers.TryGetValue(HeaderName, out var values)) return null;
            var raw = values.ToString().Trim();
            if (raw.Length == 0) return null;
            // Limita o tamanho para casar com a coluna Key (200) e evitar abuso.
            return raw.Length > 200 ? raw[..200] : raw;
        }
    }
}
