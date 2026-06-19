namespace Store.Api.Settings;

/// <summary>
/// Configuração do rate limiting (seção <c>RateLimiting</c>). Cada política é uma
/// janela fixa particionada por IP do cliente. Defaults seguros funcionam sem
/// configurar. <see cref="Enabled"/>=false desliga os limites (políticas viram
/// no-op) — útil para a maioria dos testes de integração.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    // Nomes das políticas (referenciados por [EnableRateLimiting(...)]).
    public const string CustomerLoginPolicy = "customer-login";
    public const string AdminLoginPolicy = "admin-login";
    public const string PasswordResetPolicy = "password-reset";
    public const string EmailResendPolicy = "email-resend";
    public const string CartRecoverPolicy = "cart-recover";

    public bool Enabled { get; set; } = true;

    public RateLimitPolicy CustomerLogin { get; set; } = new(5, 900);
    public RateLimitPolicy AdminLogin { get; set; } = new(5, 900);
    public RateLimitPolicy PasswordReset { get; set; } = new(5, 900);
    public RateLimitPolicy EmailResend { get; set; } = new(5, 900);
    public RateLimitPolicy CartRecover { get; set; } = new(20, 900);
    /// <summary>Limite global brando para todo o tráfego anônimo (defesa de base).</summary>
    public RateLimitPolicy GlobalAnon { get; set; } = new(300, 60);
}

public sealed record RateLimitPolicy(int PermitLimit = 5, int WindowSeconds = 900);
