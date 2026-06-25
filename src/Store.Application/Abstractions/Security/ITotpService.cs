namespace Store.Application.Abstractions.Security;

/// <summary>
/// Geração e validação de códigos TOTP (RFC 6238) para a verificação em duas
/// etapas (2FA) dos administradores. Compatível com Google Authenticator,
/// Authy, 1Password etc. (HMAC-SHA1, 6 dígitos, passo de 30s).
/// </summary>
public interface ITotpService
{
    /// <summary>Gera um novo segredo aleatório em Base32 (sem padding).</summary>
    string GenerateSecret();

    /// <summary>
    /// Monta a URI <c>otpauth://totp/...</c> usada para gerar o QR Code lido
    /// pelo app autenticador.
    /// </summary>
    string BuildOtpAuthUri(string secret, string accountName, string issuer);

    /// <summary>
    /// Valida um código de 6 dígitos contra o segredo, tolerando ±1 janela de
    /// 30s (clock skew). Retorna false para código fora da janela, malformado
    /// ou segredo inválido.
    /// </summary>
    bool VerifyCode(string secret, string code, DateTime utcNow);
}
