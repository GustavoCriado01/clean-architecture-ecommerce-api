using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Admin;

/// <summary>
/// Código de recuperação (backup) do 2FA de um administrador. É gerado em lote na
/// ativação do 2FA, guardado apenas como HASH (nunca em claro) e cada código só
/// pode ser usado UMA vez — substitui o app autenticador quando o usuário perde o
/// acesso ao segundo fator.
/// </summary>
public sealed class AdminTwoFactorBackupCode : Entity
{
    public Guid AdminUserId { get; private set; }
    public string CodeHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UsedAt { get; private set; }

    public bool IsUsed => UsedAt.HasValue;

    private AdminTwoFactorBackupCode() { }

    public AdminTwoFactorBackupCode(Guid adminUserId, string codeHash, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório.");
        if (string.IsNullOrWhiteSpace(codeHash)) throw new DomainException("Hash do código é obrigatório.");
        AdminUserId = adminUserId;
        CodeHash = codeHash;
        CreatedAt = now;
    }

    public void MarkUsed(DateTime now)
    {
        if (IsUsed) throw new DomainException("Código de backup já foi utilizado.");
        UsedAt = now;
    }
}
