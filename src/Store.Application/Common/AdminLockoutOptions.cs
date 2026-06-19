namespace Store.Application.Common;

/// <summary>
/// Política de bloqueio (lockout) por brute-force no login administrativo
/// (Options Pattern, seção <c>AdminLockout</c>). Lockout é aplicado apenas a
/// <c>AdminUser</c> — clientes usam só rate limit (evita DoS de bloqueio de conta).
/// </summary>
public sealed class AdminLockoutOptions
{
    public const string SectionName = "AdminLockout";

    /// <summary>Falhas dentro da janela que disparam o bloqueio.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>Janela de contagem das falhas.</summary>
    public int WindowMinutes { get; set; } = 15;

    /// <summary>Duração do bloqueio após atingir o limite.</summary>
    public int LockoutMinutes { get; set; } = 15;

    public TimeSpan Window => TimeSpan.FromMinutes(Math.Max(1, WindowMinutes));
    public TimeSpan Lockout => TimeSpan.FromMinutes(Math.Max(1, LockoutMinutes));
}
