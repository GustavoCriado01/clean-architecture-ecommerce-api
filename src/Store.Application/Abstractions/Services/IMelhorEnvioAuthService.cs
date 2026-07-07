namespace Store.Application.Abstractions.Services;

/// <summary>
/// Orquestra o OAuth do Melhor Envio (ADR-054): monta a URL de autorização, troca o
/// code por tokens, faz refresh, informa o status e desconecta. Conta única na v1.
/// </summary>
public interface IMelhorEnvioAuthService
{
    /// <summary>Monta a URL de autorização (com <c>state</c> anti-CSRF assinado).</summary>
    string BuildAuthorizeUrl();

    /// <summary>
    /// Trata o callback OAuth: valida o <paramref name="state"/>, troca o
    /// <paramref name="code"/> por tokens e persiste a credencial cifrada.
    /// </summary>
    Task HandleCallbackAsync(string code, string state, CancellationToken cancellationToken);

    /// <summary>Status da conexão para o Admin (nunca expõe tokens).</summary>
    Task<MelhorEnvioStatusDto> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Remove a credencial (desconecta a loja do Melhor Envio).</summary>
    Task DisconnectAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Devolve um access token válido (decifrado), fazendo refresh-ahead se estiver perto
    /// de expirar. Lança <c>MelhorEnvioNotConnectedException</c> se não conectado / refresh expirado.
    /// Usado pelos providers de cotação/envio (Fases 3–4).
    /// </summary>
    Task<string> GetValidAccessTokenAsync(CancellationToken cancellationToken);

    /// <summary>Força um refresh do token (usado pelo job de manutenção). Retorna true se renovou.</summary>
    Task<bool> RefreshAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Mantém a credencial válida (refresh-ahead) sem expor o token — usada pelo job diário.
    /// Retorna false silenciosamente se não conectado ou refresh token expirado.
    /// </summary>
    Task<bool> EnsureValidAsync(CancellationToken cancellationToken);
}

/// <summary>Status da integração exibido no Admin — sem qualquer dado sensível.</summary>
public sealed record MelhorEnvioStatusDto(
    bool Connected,
    bool Sandbox,
    string? AccountName,
    string? AccountEmail,
    string? Scope,
    DateTime? AccessTokenExpiresAt,
    DateTime? RefreshTokenExpiresAt,
    DateTime? ConnectedAt,
    DateTime? LastRefreshedAt,
    bool RefreshTokenExpired);
