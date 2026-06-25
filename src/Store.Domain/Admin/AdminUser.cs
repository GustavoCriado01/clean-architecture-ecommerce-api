using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Admin;

/// <summary>
/// Usuário administrativo do painel — identidade SEPARADA do <c>Customer</c>
/// (cliente da loja). Admins nunca são criados pela tela pública da Store;
/// nascem do seed inicial ou da gestão de acessos dentro do Admin.
///
/// Invariantes protegidas aqui:
/// - nome 3–200 caracteres; e-mail obrigatório (VO);
/// - exatamente UMA <see cref="AdminRole"/>;
/// - senha é definida pela Application (recebe o hash pronto), nunca em claro.
///
/// Regras que dependem de outros agregados (ex.: "não deixar o sistema sem
/// Administrator ativo") vivem na Application, pois exigem consultar o repositório.
/// </summary>
public sealed class AdminUser : AggregateRoot
{
    public string Name { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    public string? PasswordHash { get; private set; }
    public AdminRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastLoginAt { get; private set; }

    // ---- Proteção contra brute-force (lockout) ------------------------------
    // Contagem de falhas dentro de uma janela; ao atingir o limite, a conta fica
    // bloqueada até LockoutUntil. Sucesso de login zera tudo. A política (limite,
    // janela, duração) vem da Application (Options) — o domínio só aplica a regra.
    public int FailedLoginAttempts { get; private set; }
    public DateTime? FirstFailedLoginAt { get; private set; }
    public DateTime? LockoutUntil { get; private set; }

    public bool IsLockedOut(DateTime now) => LockoutUntil is not null && now < LockoutUntil;

    /// <summary>
    /// Quando true, o admin só pode trocar a própria senha — usado no fluxo de
    /// senha temporária (criação e reset). Vira false após <see cref="ChangePassword"/>.
    /// </summary>
    public bool MustChangePassword { get; private set; }

    public bool HasPassword => !string.IsNullOrEmpty(PasswordHash);

    // ---- Verificação em duas etapas (2FA / TOTP) ----------------------------
    // O segredo é definido na configuração e fica PENDENTE até a confirmação com
    // um código válido (EnableTwoFactor). Códigos de backup ficam hasheados.
    public bool TwoFactorEnabled { get; private set; }
    public string? TwoFactorSecret { get; private set; }

    private readonly List<AdminTwoFactorBackupCode> _backupCodes = new();
    public IReadOnlyCollection<AdminTwoFactorBackupCode> BackupCodes => _backupCodes.AsReadOnly();

    private AdminUser() { }

    public AdminUser(string name, Email email, AdminRole role, DateTime? now = null)
    {
        if (email is null) throw new DomainException("E-mail é obrigatório.");
        SetName(name);
        Email = email;
        Role = ValidateRole(role);
        IsActive = true;
        CreatedAt = now ?? DateTime.UtcNow;
    }

    public void Rename(string name) => SetName(name);

    public void ChangeEmail(Email email) =>
        Email = email ?? throw new DomainException("E-mail é obrigatório.");

    public void ChangeRole(AdminRole role) => Role = ValidateRole(role);

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    /// <summary>Login bem-sucedido: registra o acesso e zera o estado de lockout.</summary>
    public void RegisterLogin(DateTime? now = null)
    {
        LastLoginAt = now ?? DateTime.UtcNow;
        FailedLoginAttempts = 0;
        FirstFailedLoginAt = null;
        LockoutUntil = null;
    }

    /// <summary>
    /// Registra uma tentativa de login falha. Conta falhas dentro de
    /// <paramref name="window"/>; ao atingir <paramref name="maxAttempts"/>,
    /// bloqueia a conta por <paramref name="lockoutDuration"/> e reinicia o
    /// contador. Retorna <c>true</c> se esta falha disparou o bloqueio.
    /// </summary>
    public bool RegisterFailedLogin(DateTime now, int maxAttempts, TimeSpan window, TimeSpan lockoutDuration)
    {
        if (FirstFailedLoginAt is null || now - FirstFailedLoginAt > window)
        {
            FirstFailedLoginAt = now;
            FailedLoginAttempts = 1;
        }
        else
        {
            FailedLoginAttempts++;
        }

        if (FailedLoginAttempts >= maxAttempts)
        {
            LockoutUntil = now.Add(lockoutDuration);
            FailedLoginAttempts = 0;
            FirstFailedLoginAt = null;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Define uma senha TEMPORÁRIA (criação ou reset). Exige troca no próximo
    /// acesso (<see cref="MustChangePassword"/> = true). O hash é produzido pela
    /// Application (IPasswordHasher) — o domínio só o armazena.
    /// </summary>
    public void SetTemporaryPassword(string hash)
    {
        PasswordHash = RequireHash(hash);
        MustChangePassword = true;
    }

    /// <summary>
    /// Troca definitiva da senha pelo próprio admin. Limpa a exigência de troca.
    /// </summary>
    public void ChangePassword(string hash)
    {
        PasswordHash = RequireHash(hash);
        MustChangePassword = false;
    }

    // ---- 2FA --------------------------------------------------------------

    /// <summary>
    /// Inicia a configuração do 2FA guardando o segredo TOTP (Base32) como
    /// PENDENTE. Só passa a valer após <see cref="EnableTwoFactor"/> confirmar
    /// com um código gerado pelo app autenticador.
    /// </summary>
    public void StartTwoFactorSetup(string secret)
    {
        if (TwoFactorEnabled)
            throw new DomainException("A verificação em duas etapas já está ativa. Desative-a antes de configurar novamente.");
        if (string.IsNullOrWhiteSpace(secret))
            throw new DomainException("Segredo 2FA é obrigatório.");
        TwoFactorSecret = secret;
    }

    /// <summary>
    /// Ativa o 2FA após a confirmação do código e substitui os códigos de backup.
    /// </summary>
    public void EnableTwoFactor(IEnumerable<AdminTwoFactorBackupCode> backupCodes)
    {
        if (string.IsNullOrWhiteSpace(TwoFactorSecret))
            throw new DomainException("Inicie a configuração do 2FA antes de ativá-lo.");
        TwoFactorEnabled = true;
        _backupCodes.Clear();
        _backupCodes.AddRange(backupCodes);
    }

    /// <summary>Desativa o 2FA e descarta segredo e códigos de backup.</summary>
    public void DisableTwoFactor()
    {
        TwoFactorEnabled = false;
        TwoFactorSecret = null;
        _backupCodes.Clear();
    }

    /// <summary>Marca um código de backup (já validado pela Application) como usado.</summary>
    public void ConsumeBackupCode(AdminTwoFactorBackupCode code, DateTime now)
    {
        if (!_backupCodes.Contains(code))
            throw new DomainException("Código de backup não pertence a este administrador.");
        code.MarkUsed(now);
    }

    private void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Nome é obrigatório.");
        var trimmed = name.Trim();
        if (trimmed.Length is < 3 or > 200)
            throw new DomainException("Nome deve ter entre 3 e 200 caracteres.");
        Name = trimmed;
    }

    private static AdminRole ValidateRole(AdminRole role)
    {
        if (!Enum.IsDefined(typeof(AdminRole), role))
            throw new DomainException("Perfil administrativo inválido.");
        return role;
    }

    private static string RequireHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new DomainException("Hash de senha é obrigatório.");
        return hash;
    }
}
