namespace Store.Api.Auth;

/// <summary>
/// Claim que marca um JWT como "desafio 2FA" — emitido após a senha correta
/// quando o admin tem 2FA ativo. Esse token NÃO concede acesso administrativo
/// (sem role "Admin"); só serve para completar o login em <c>/api/admin/auth/2fa</c>.
/// </summary>
public static class TwoFactorChallengeClaim
{
    public const string Type = "twofa";
    public const string PendingValue = "pending";
}
