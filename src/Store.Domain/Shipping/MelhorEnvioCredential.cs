using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Shipping;

/// <summary>
/// Credencial OAuth do Melhor Envio (ADR-054) — conta única da loja na v1 (uma linha).
///
/// <para>
/// Os tokens são armazenados JÁ CIFRADOS (envelope opaco produzido por
/// <c>ISecretProtector</c>); o domínio não conhece criptografia — apenas guarda as
/// strings e as regras de expiração. O serviço de aplicação cifra antes de construir
/// e decifra depois de carregar.
/// </para>
/// </summary>
public sealed class MelhorEnvioCredential : AggregateRoot
{
    /// <summary>Access token cifrado (envelope opaco). Válido ~30 dias.</summary>
    public string AccessTokenCipher { get; private set; } = null!;

    /// <summary>Refresh token cifrado (envelope opaco). Válido ~45 dias.</summary>
    public string RefreshTokenCipher { get; private set; } = null!;

    public string TokenType { get; private set; } = "Bearer";
    public DateTime AccessTokenExpiresAt { get; private set; }
    public DateTime RefreshTokenExpiresAt { get; private set; }
    public string Scope { get; private set; } = string.Empty;
    public bool Sandbox { get; private set; }

    /// <summary>Identificação da conta conectada (de <c>/api/v2/me</c>), para exibir no status. Opcional.</summary>
    public string? AccountName { get; private set; }
    public string? AccountEmail { get; private set; }

    public DateTime ConnectedAt { get; private set; }
    public DateTime? LastRefreshedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private MelhorEnvioCredential() { }

    public MelhorEnvioCredential(
        string accessTokenCipher,
        string refreshTokenCipher,
        string tokenType,
        DateTime accessTokenExpiresAt,
        DateTime refreshTokenExpiresAt,
        string scope,
        bool sandbox,
        DateTime now)
    {
        AccessTokenCipher = Require(accessTokenCipher, nameof(accessTokenCipher));
        RefreshTokenCipher = Require(refreshTokenCipher, nameof(refreshTokenCipher));
        TokenType = string.IsNullOrWhiteSpace(tokenType) ? "Bearer" : tokenType.Trim();
        AccessTokenExpiresAt = accessTokenExpiresAt;
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
        Scope = scope?.Trim() ?? string.Empty;
        Sandbox = sandbox;
        ConnectedAt = now;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Atualiza os tokens após um refresh OAuth bem-sucedido.</summary>
    public void UpdateTokens(
        string accessTokenCipher,
        string refreshTokenCipher,
        string tokenType,
        DateTime accessTokenExpiresAt,
        DateTime refreshTokenExpiresAt,
        DateTime now)
    {
        AccessTokenCipher = Require(accessTokenCipher, nameof(accessTokenCipher));
        RefreshTokenCipher = Require(refreshTokenCipher, nameof(refreshTokenCipher));
        if (!string.IsNullOrWhiteSpace(tokenType)) TokenType = tokenType.Trim();
        AccessTokenExpiresAt = accessTokenExpiresAt;
        RefreshTokenExpiresAt = refreshTokenExpiresAt;
        LastRefreshedAt = now;
        UpdatedAt = now;
    }

    public void SetAccount(string? name, string? email, DateTime now)
    {
        AccountName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        AccountEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        UpdatedAt = now;
    }

    /// <summary>True quando o access token já expirou ou está dentro da janela de folga (refresh-ahead).</summary>
    public bool AccessTokenNeedsRefresh(DateTime now, TimeSpan skew) => now >= AccessTokenExpiresAt - skew;

    /// <summary>True quando o refresh token expirou — exige reautorização manual pelo Admin.</summary>
    public bool RefreshTokenExpired(DateTime now) => now >= RefreshTokenExpiresAt;

    private static string Require(string value, string name) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new DomainException($"{name} é obrigatório.")
            : value;
}
