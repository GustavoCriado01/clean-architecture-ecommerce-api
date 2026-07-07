using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Application.Common;
using Store.Domain.Shipping;
using Store.Infrastructure.Options;

namespace Store.Infrastructure.Services.Shipping.MelhorEnvio;

/// <summary>
/// Orquestra o OAuth do Melhor Envio (ADR-054). Conta única: no máximo uma credencial.
/// O <c>state</c> anti-CSRF é um token assinado (cifrado por <see cref="ISecretProtector"/>)
/// com validade curta — sem estado no servidor. Tokens ficam cifrados em repouso.
/// </summary>
internal sealed class MelhorEnvioAuthService : IMelhorEnvioAuthService
{
    // Folga para refresh-ahead: renova o access token 2 dias antes de expirar.
    private static readonly TimeSpan RefreshSkew = TimeSpan.FromDays(2);
    // Validade do refresh token (documentada em 45 dias) — recomputada a cada grant.
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(45);
    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(10);

    private readonly MelhorEnvioClient _client;
    private readonly IMelhorEnvioCredentialRepository _repository;
    private readonly ISecretProtector _protector;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IOptionsMonitor<MelhorEnvioOptions> _options;
    private readonly ILogger<MelhorEnvioAuthService> _logger;

    public MelhorEnvioAuthService(
        MelhorEnvioClient client,
        IMelhorEnvioCredentialRepository repository,
        ISecretProtector protector,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IOptionsMonitor<MelhorEnvioOptions> options,
        ILogger<MelhorEnvioAuthService> logger)
    {
        _client = client;
        _repository = repository;
        _protector = protector;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    public string BuildAuthorizeUrl()
    {
        var opt = _options.CurrentValue;
        var statePayload = $"{Guid.NewGuid():N}|{_clock.UtcNow.Add(StateLifetime):O}";
        var state = _protector.Protect(statePayload);

        var query =
            $"?client_id={Uri.EscapeDataString(opt.ClientId)}" +
            $"&redirect_uri={Uri.EscapeDataString(opt.RedirectUri)}" +
            "&response_type=code" +
            $"&state={Uri.EscapeDataString(state)}" +
            $"&scope={Uri.EscapeDataString(opt.Scopes)}";

        return $"{opt.NormalizedBaseUrl}/oauth/authorize{query}";
    }

    public async Task HandleCallbackAsync(string code, string state, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new BusinessRuleException("Código de autorização ausente.", "melhor_envio_invalid_callback");

        ValidateState(state);

        var token = await _client.ExchangeCodeAsync(code, cancellationToken);
        await PersistAsync(token, cancellationToken);
        _logger.LogInformation("Melhor Envio conectado com sucesso (sandbox={Sandbox}).", _options.CurrentValue.Sandbox);
    }

    public async Task<MelhorEnvioStatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var cred = await _repository.GetAsync(cancellationToken);
        if (cred is null)
            return new MelhorEnvioStatusDto(false, _options.CurrentValue.Sandbox, null, null, null, null, null, null, null, false);

        return new MelhorEnvioStatusDto(
            Connected: true,
            Sandbox: cred.Sandbox,
            AccountName: cred.AccountName,
            AccountEmail: cred.AccountEmail,
            Scope: cred.Scope,
            AccessTokenExpiresAt: cred.AccessTokenExpiresAt,
            RefreshTokenExpiresAt: cred.RefreshTokenExpiresAt,
            ConnectedAt: cred.ConnectedAt,
            LastRefreshedAt: cred.LastRefreshedAt,
            RefreshTokenExpired: cred.RefreshTokenExpired(_clock.UtcNow));
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        var cred = await _repository.GetAsync(cancellationToken);
        if (cred is null) return;
        _repository.Remove(cred);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Melhor Envio desconectado.");
    }

    public async Task<string> GetValidAccessTokenAsync(CancellationToken cancellationToken)
    {
        var cred = await _repository.GetAsync(cancellationToken) ?? throw NotConnected();
        var now = _clock.UtcNow;

        if (cred.RefreshTokenExpired(now))
            throw NotConnected();

        if (cred.AccessTokenNeedsRefresh(now, RefreshSkew))
            await RefreshCredentialAsync(cred, cancellationToken);

        return _protector.Unprotect(cred.AccessTokenCipher);
    }

    public async Task<bool> RefreshAsync(CancellationToken cancellationToken)
    {
        var cred = await _repository.GetAsync(cancellationToken);
        if (cred is null) return false;

        if (cred.RefreshTokenExpired(_clock.UtcNow))
        {
            _logger.LogWarning("Refresh token do Melhor Envio expirado — reautorização manual necessária.");
            return false;
        }

        await RefreshCredentialAsync(cred, cancellationToken);
        return true;
    }

    public async Task<bool> EnsureValidAsync(CancellationToken cancellationToken)
    {
        var cred = await _repository.GetAsync(cancellationToken);
        if (cred is null) return false;

        var now = _clock.UtcNow;
        if (cred.RefreshTokenExpired(now))
        {
            _logger.LogWarning("Refresh token do Melhor Envio expirado — reautorização manual necessária.");
            return false;
        }

        if (cred.AccessTokenNeedsRefresh(now, RefreshSkew))
            await RefreshCredentialAsync(cred, cancellationToken);

        return true;
    }

    private async Task RefreshCredentialAsync(MelhorEnvioCredential cred, CancellationToken cancellationToken)
    {
        var refreshToken = _protector.Unprotect(cred.RefreshTokenCipher);
        var token = await _client.RefreshAsync(refreshToken, cancellationToken);
        var now = _clock.UtcNow;

        cred.UpdateTokens(
            _protector.Protect(token.AccessToken),
            _protector.Protect(token.RefreshToken),
            token.TokenType,
            now.AddSeconds(token.ExpiresIn),
            now.Add(RefreshTokenLifetime),
            now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Token do Melhor Envio renovado.");
    }

    private async Task PersistAsync(MelhorEnvioTokenResponse token, CancellationToken cancellationToken)
    {
        var opt = _options.CurrentValue;
        var now = _clock.UtcNow;
        var accessCipher = _protector.Protect(token.AccessToken);
        var refreshCipher = _protector.Protect(token.RefreshToken);
        var accessExpiresAt = now.AddSeconds(token.ExpiresIn);
        var refreshExpiresAt = now.Add(RefreshTokenLifetime);

        var existing = await _repository.GetAsync(cancellationToken);

        // Trocou de ambiente (sandbox↔prod) → substitui a credencial inteira.
        if (existing is not null && existing.Sandbox != opt.Sandbox)
        {
            _repository.Remove(existing);
            existing = null;
        }

        if (existing is null)
        {
            _repository.Add(new MelhorEnvioCredential(
                accessCipher, refreshCipher, token.TokenType,
                accessExpiresAt, refreshExpiresAt, opt.Scopes, opt.Sandbox, now));
        }
        else
        {
            existing.UpdateTokens(accessCipher, refreshCipher, token.TokenType, accessExpiresAt, refreshExpiresAt, now);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void ValidateState(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
            throw InvalidState();

        string payload;
        try
        {
            payload = _protector.Unprotect(state);
        }
        catch (Exception)
        {
            throw InvalidState();
        }

        var parts = payload.Split('|');
        if (parts.Length != 2 || !DateTime.TryParse(
                parts[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out var expiresAt))
            throw InvalidState();

        if (_clock.UtcNow > expiresAt)
            throw new BusinessRuleException("Autorização expirada. Tente conectar novamente.", "melhor_envio_state_expired");
    }

    private static BusinessRuleException InvalidState() =>
        new("Requisição de autorização inválida (state).", "melhor_envio_invalid_state");

    private static BusinessRuleException NotConnected() =>
        new("Loja não está conectada ao Melhor Envio. Autorize a integração no Admin.", "melhor_envio_not_connected");
}
