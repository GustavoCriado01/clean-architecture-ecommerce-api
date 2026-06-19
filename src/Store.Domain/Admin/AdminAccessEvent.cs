namespace Store.Domain.Admin;

/// <summary>
/// Tipos de evento de acesso/autenticação administrativa registrados no
/// <see cref="AdminAccessLog"/>. Separados da auditoria de negócio
/// (<c>AdminAuditLog</c>): login falho não tem ator identificado e gera volume.
/// </summary>
public enum AdminAccessEvent
{
    /// <summary>Login admin bem-sucedido.</summary>
    LoginSucceeded = 0,
    /// <summary>Credenciais inválidas (e-mail inexistente ou senha errada).</summary>
    LoginFailed = 1,
    /// <summary>Conta existente porém inativa tentou logar.</summary>
    LoginBlockedInactive = 2,
    /// <summary>Conta bloqueada temporariamente por brute-force.</summary>
    LoginLockedOut = 3,
    /// <summary>Acesso negado a recurso admin por falta de permissão/role (403).</summary>
    AccessDenied = 4,
    /// <summary>Acesso a recurso admin sem autenticação (401).</summary>
    Unauthenticated = 5,
}
