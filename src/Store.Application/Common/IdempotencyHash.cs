using System.Security.Cryptography;
using System.Text;

namespace Store.Application.Common;

/// <summary>
/// Gera o hash do payload de uma operação idempotente (ADR-040). A mesma
/// <c>Idempotency-Key</c> com payload diferente resulta em hash diferente →
/// conflito (409). Não inclui dados sensíveis (PAN/CVV/token).
/// </summary>
public static class IdempotencyHash
{
    public static string Of(params object?[] parts)
    {
        var raw = string.Join("|", parts.Select(p => p?.ToString() ?? string.Empty));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes);
    }
}
