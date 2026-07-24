using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;
using Store.Domain.ValueObjects;

namespace Store.Domain.Customers;

public sealed class Customer : AggregateRoot, ISoftDeletable
{
    public const string DefaultRole = "Customer";
    public const string AdminRole = "Admin";

    // Celular brasileiro: 11 dígitos — DDD (2) + 9 + 8 dígitos. Ex.: 11999999999.
    // Frontend mascara como (00) 00000-0000; backend persiste só dígitos.
    // Telefone fixo (10 dígitos) é rejeitado de propósito.
    private static readonly Regex PhoneRegex = new(@"^[1-9][0-9]9[0-9]{8}$", RegexOptions.Compiled);

    public const string InvalidPhoneMessage =
        "Telefone inválido. Informe um celular com DDD: (00) 00000-0000.";

    private readonly List<CustomerAddress> _addresses = new();

    public string Name { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    /// <summary>Telefone celular (opcional). Null quando o cliente não informou. Validado quando presente.</summary>
    public string? Phone { get; private set; }
    /// <summary>Documento fiscal (CPF/CNPJ). Opcional — LGPD: não expor em endpoints públicos.</summary>
    public string? Document { get; private set; }
    /// <summary>Natureza do cadastro (PF/PJ). Opcional.</summary>
    public CustomerType? Type { get; private set; }
    public string Role { get; private set; } = DefaultRole;
    public string? PasswordHash { get; private set; }
    public DateTime CreatedAt { get; private set; }
    /// <summary>
    /// Consentimento (LGPD) para comunicações de marketing — hoje usado pela
    /// recuperação de carrinho abandonado. Default opt-in (true): o cliente se
    /// cadastra para comprar e o lembrete é sobre o próprio carrinho; sempre
    /// reversível. E-mails transacionais (pedido) não dependem deste flag.
    /// </summary>
    public bool AcceptsMarketingEmails { get; private set; } = true;
    public DateTime? EmailConfirmedAt { get; private set; }
    public string? EmailConfirmationCode { get; private set; }
    public DateTime? EmailConfirmationCodeExpiresAt { get; private set; }
    /// <summary>Quando o último código de confirmação foi gerado/enviado (cooldown de reenvio).</summary>
    public DateTime? EmailConfirmationSentAt { get; private set; }
    // BUGFIX SPRINT — recuperação de senha. Token de uso único, expira (default
    // 30 min). Não há hash do código porque (1) brute-force é mitigado por
    // rate-limit no front e validação curta no back, (2) o segredo é o e-mail
    // do usuário + janela curta — segue o mesmo modelo do EmailConfirmationCode.
    public string? PasswordResetCode { get; private set; }
    public DateTime? PasswordResetCodeExpiresAt { get; private set; }
    public IReadOnlyCollection<CustomerAddress> Addresses => _addresses.AsReadOnly();

    // Delete lógico (ADR-038). NÃO é anonimização LGPD. Cliente
    // removido não loga e não compra; pedidos antigos são preservados e visíveis
    // ao Admin.
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByAdminUserId { get; private set; }
    public string? DeleteReason { get; private set; }

    // LGPD (ADR-045) — anonimização é um estado DISTINTO do soft delete (ADR-038):
    // remove/mascarra os dados pessoais e bloqueia o login de forma derivada
    // (ver CanLogin), preservando pedidos/pagamentos/auditoria.
    public bool IsAnonymized { get; private set; }
    public DateTime? AnonymizedAt { get; private set; }
    public string? AnonymizationReason { get; private set; }
    public DateTime? DeletionRequestedAt { get; private set; }

    // LGPD — consentimentos e versões aceitas no cadastro.
    public DateTime? TermsAcceptedAt { get; private set; }
    public string? TermsVersion { get; private set; }
    public DateTime? PrivacyPolicyAcceptedAt { get; private set; }
    public string? PrivacyPolicyVersion { get; private set; }
    public DateTime? MarketingConsentAcceptedAt { get; private set; }

    // HOTFIX — política de confirmação: conta não confirmada pode comprar por
    // até 30 dias; depois disso, o checkout é bloqueado até confirmar.
    public static readonly TimeSpan EmailConfirmationGracePeriod = TimeSpan.FromDays(30);
    // Cooldown entre reenvios de código de confirmação.
    public static readonly TimeSpan EmailConfirmationResendCooldown = TimeSpan.FromMinutes(2);

    public bool HasPassword => !string.IsNullOrEmpty(PasswordHash);
    public bool IsEmailConfirmed => EmailConfirmedAt is not null;

    /// <summary>
    /// LGPD (ADR-045): conta anonimizada (ou removida) não pode autenticar. O login
    /// deriva o bloqueio deste estado, sem coluna dedicada.
    /// </summary>
    public bool CanLogin => !IsAnonymized && !IsDeleted;

    /// <summary>Indica que há uma solicitação de exclusão pendente.</summary>
    public bool HasPendingDeletionRequest => DeletionRequestedAt is not null && !IsAnonymized;

    /// <summary>
    /// Bloqueio de compra: e-mail não confirmado E cadastro com mais de 30 dias.
    /// Contas recém-criadas/dentro da janela e contas confirmadas compram normalmente.
    /// </summary>
    public bool IsPurchaseBlocked(DateTime now) =>
        !IsEmailConfirmed && (now - CreatedAt) > EmailConfirmationGracePeriod;

    /// <summary>Momento a partir do qual um novo reenvio de código é permitido.</summary>
    public DateTime? EmailConfirmationResendAvailableAt =>
        EmailConfirmationSentAt?.Add(EmailConfirmationResendCooldown);

    public bool CanResendConfirmationCode(DateTime now) =>
        EmailConfirmationResendAvailableAt is null || now >= EmailConfirmationResendAvailableAt;

    private Customer() { }

    public Customer(string name, Email email, string? phone = null, DateTime? now = null)
    {
        if (email is null) throw new DomainException("E-mail é obrigatório.");
        SetName(name);
        Email = email;
        SetPhone(phone);
        Role = DefaultRole;
        CreatedAt = now ?? DateTime.UtcNow;
        AcceptsMarketingEmails = true;
    }

    public void Rename(string name) => SetName(name);

    /// <summary>
    /// Define/atualiza o perfil fiscal (documento + tipo PF/PJ). Opcional; ponto de
    /// extensão para uma futura tela de dados fiscais. Documento vazio é normalizado para null.
    /// </summary>
    public void SetFiscalProfile(string? document, CustomerType? type)
    {
        Document = string.IsNullOrWhiteSpace(document) ? null : document.Trim();
        Type = type;
    }

    /// <summary>
    /// Define o consentimento de marketing (opt-in/opt-out). Registra o momento do
    /// aceite quando passa a aceitar (LGPD — rastreabilidade do consentimento).
    /// </summary>
    public void SetMarketingEmailConsent(bool accepts, DateTime? now = null)
    {
        AcceptsMarketingEmails = accepts;
        MarketingConsentAcceptedAt = accepts ? (now ?? DateTime.UtcNow) : null;
    }

    /// <summary>
    /// LGPD (ADR-045): registra o aceite de Termos de Uso e Política de Privacidade
    /// (data + versão) e o consentimento de marketing no cadastro. Marketing é opt-in
    /// explícito (default false na origem).
    /// </summary>
    public void RecordSignupConsents(
        string termsVersion,
        string privacyPolicyVersion,
        bool acceptsMarketing,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(termsVersion)) throw new DomainException("Versão dos termos é obrigatória.");
        if (string.IsNullOrWhiteSpace(privacyPolicyVersion)) throw new DomainException("Versão da política é obrigatória.");

        TermsAcceptedAt = now;
        TermsVersion = termsVersion.Trim();
        PrivacyPolicyAcceptedAt = now;
        PrivacyPolicyVersion = privacyPolicyVersion.Trim();
        SetMarketingEmailConsent(acceptsMarketing, now);
    }

    /// <summary>LGPD: marca que o cliente solicitou a exclusão (conta entra em análise).</summary>
    public void MarkDeletionRequested(DateTime now)
    {
        if (IsAnonymized) throw new DomainException("Conta já anonimizada.");
        DeletionRequestedAt = now;
    }

    /// <summary>LGPD: limpa a marca de solicitação (cliente cancelou ou Admin rejeitou).</summary>
    public void ClearDeletionRequest() => DeletionRequestedAt = null;

    /// <summary>
    /// LGPD (ADR-045) — anonimização básica. IDEMPOTENTE: se já anonimizado, não faz nada
    /// (não reescreve e-mail/flags). Remove/mascarra os dados pessoais do CADASTRO,
    /// revoga marketing, invalida senha/tokens e bloqueia login (via <see cref="CanLogin"/>).
    /// NÃO toca pedidos/snapshots/pagamentos/auditoria. Os endereços salvos são removidos
    /// aqui (são owned do agregado); a camada de aplicação cuida de carrinho/wishlist/recuperação.
    /// </summary>
    public void Anonymize(string? reason, DateTime now)
    {
        if (IsAnonymized) return; // idempotente

        Name = "Cliente Anonimizado";
        Email = new Email($"deleted-customer-{Id:N}@anonymous.local");
        Phone = null; // coluna agora é nullable: ausência real em vez de placeholder
        Document = null;
        Type = null;

        // Invalida credenciais e tokens (sessão/refresh/reset/confirmação).
        PasswordHash = null;
        PasswordResetCode = null;
        PasswordResetCodeExpiresAt = null;
        EmailConfirmationCode = null;
        EmailConfirmationCodeExpiresAt = null;
        EmailConfirmationSentAt = null;

        // Revoga marketing e remove endereços salvos da conta.
        AcceptsMarketingEmails = false;
        MarketingConsentAcceptedAt = null;
        _addresses.Clear();

        IsAnonymized = true;
        AnonymizedAt = now;
        AnonymizationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DeletionRequestedAt = null;
    }

    public void ChangeEmail(Email email)
    {
        Email = email ?? throw new DomainException("E-mail é obrigatório.");
    }

    /// <summary>
    /// Define o telefone (opcional). Ausência (null/vazio/branco) é permitida e
    /// normalizada para null. Quando preenchido, o formato continua obrigatório
    /// (celular BR com DDD) — opcional ≠ inválido.
    /// </summary>
    public void SetPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            Phone = null;
            return;
        }
        var digits = OnlyDigits(phone);
        if (!PhoneRegex.IsMatch(digits))
            throw new DomainException(InvalidPhoneMessage);
        Phone = digits;
    }

    private static string OnlyDigits(string value)
    {
        // Aceita máscara `(11) 99999-9999` e devolve só os dígitos `11999999999`.
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
            if (char.IsDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>
    /// Sets the password hash. The aggregate intentionally does not know how
    /// to hash — that responsibility belongs to <c>IPasswordHasher</c> in the
    /// Application layer. We accept the already-hashed string and store it.
    /// </summary>
    public void SetPasswordHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new DomainException("Hash de senha é obrigatório.");
        PasswordHash = hash;
    }

    public void PromoteToAdmin() => Role = AdminRole;
    public void DemoteToCustomer() => Role = DefaultRole;

    /// <summary>
    /// Delete lógico (ADR-038). Bloqueia login e compra; preserva pedidos antigos.
    /// Não anonimiza dados pessoais — isso é uma feature LGPD futura.
    /// </summary>
    public void SoftDelete(Guid adminUserId, string? reason, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para remover.");
        if (IsDeleted) throw new DomainException("Cliente já está removido.");

        IsDeleted = true;
        DeletedAt = now;
        DeletedByAdminUserId = adminUserId;
        DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>
    /// Restaura um cliente removido. O conflito de e-mail com outro cliente ativo
    /// é validado na camada de aplicação antes de chamar.
    /// </summary>
    public void Restore(Guid adminUserId, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório para restaurar.");
        if (!IsDeleted) throw new DomainException("Cliente não está removido.");

        IsDeleted = false;
        DeletedAt = null;
        DeletedByAdminUserId = null;
        DeleteReason = null;
    }

    public void MarkEmailAsConfirmed(DateTime? now = null)
    {
        EmailConfirmedAt = now ?? DateTime.UtcNow;
        EmailConfirmationCode = null;
        EmailConfirmationCodeExpiresAt = null;
    }

    /// <summary>
    /// Generates a new 6-digit numeric confirmation code with the given TTL.
    /// The plaintext code is returned to the caller so it can be e-mailed —
    /// it is also stored on the aggregate for later comparison. There's no
    /// hashing because brute-force is rate-limited at the API layer (out of
    /// scope for the MVP) and codes auto-expire.
    /// </summary>
    public string GenerateEmailConfirmationCode(DateTime? now = null, TimeSpan? ttl = null)
    {
        if (IsEmailConfirmed)
            throw new DomainException("E-mail já confirmado.");
        var current = now ?? DateTime.UtcNow;
        var expiry = current.Add(ttl ?? TimeSpan.FromMinutes(30));
        var code = System.Security.Cryptography.RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        EmailConfirmationCode = code;
        EmailConfirmationCodeExpiresAt = expiry;
        EmailConfirmationSentAt = current;
        return code;
    }

    /// <summary>
    /// BUGFIX SPRINT — gera um código numérico de 6 dígitos para recuperação de
    /// senha, com TTL (default 30 min). Substitui qualquer código pendente
    /// (regrava). Retorna o plaintext para envio por e-mail.
    /// </summary>
    public string RequestPasswordReset(DateTime? now = null, TimeSpan? ttl = null)
    {
        if (!HasPassword)
            throw new DomainException("Cliente sem senha ativa não pode redefinir.");
        var current = now ?? DateTime.UtcNow;
        var code = System.Security.Cryptography.RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        PasswordResetCode = code;
        PasswordResetCodeExpiresAt = current.Add(ttl ?? TimeSpan.FromMinutes(30));
        return code;
    }

    /// <summary>
    /// BUGFIX SPRINT — consome o token de redefinição e troca o hash da senha.
    /// Lança quando: não há token ativo, token expirado, código diferente,
    /// hash vazio. Após sucesso, invalida o token (uso único).
    /// </summary>
    public void ResetPassword(string code, string newPasswordHash, DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Código de redefinição é obrigatório.");
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            throw new DomainException("Hash de senha é obrigatório.");
        if (string.IsNullOrEmpty(PasswordResetCode))
            throw new DomainException("Nenhum código de redefinição ativo.");

        var current = now ?? DateTime.UtcNow;
        if (PasswordResetCodeExpiresAt is null || current > PasswordResetCodeExpiresAt)
            throw new DomainException("Código de redefinição expirado.");
        if (!string.Equals(code.Trim(), PasswordResetCode, StringComparison.Ordinal))
            throw new DomainException("Código de redefinição inválido.");

        PasswordHash = newPasswordHash;
        PasswordResetCode = null;
        PasswordResetCodeExpiresAt = null;
    }

    public void ConfirmEmail(string code, DateTime? now = null)
    {
        if (IsEmailConfirmed)
            throw new DomainException("E-mail já confirmado.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Código de confirmação é obrigatório.");
        if (string.IsNullOrEmpty(EmailConfirmationCode))
            throw new DomainException("Nenhum código de confirmação ativo.");
        var current = now ?? DateTime.UtcNow;
        if (EmailConfirmationCodeExpiresAt is null || current > EmailConfirmationCodeExpiresAt)
            throw new DomainException("Código de confirmação expirado.");
        if (!string.Equals(code.Trim(), EmailConfirmationCode, StringComparison.Ordinal))
            throw new DomainException("Código de confirmação inválido.");
        MarkEmailAsConfirmed(current);
    }

    public Guid AddAddress(Address address, bool isPrimary)
    {
        if (address is null) throw new DomainException("Endereço é obrigatório.");

        if (isPrimary)
        {
            foreach (var existing in _addresses)
                existing.UnmarkAsPrimary();
        }

        var customerAddress = new CustomerAddress(address, isPrimary);
        _addresses.Add(customerAddress);
        return customerAddress.Id;
    }

    public void UpdateAddress(Guid addressId, Address address)
    {
        if (address is null) throw new DomainException("Endereço é obrigatório.");
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new DomainException("Endereço não encontrado.");
        target.ChangeAddress(address);
    }

    public void RemoveAddress(Guid addressId)
    {
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new DomainException("Endereço não encontrado.");
        var wasPrimary = target.IsPrimary;
        _addresses.Remove(target);

        // Consistência: se removeu o principal e ainda restam endereços, promove
        // o primeiro remanescente para principal (cliente não fica sem principal).
        if (wasPrimary && _addresses.Count > 0 && _addresses.All(a => !a.IsPrimary))
            _addresses[0].MarkAsPrimary();
    }

    public void MarkAddressAsPrimary(Guid addressId)
    {
        var target = _addresses.FirstOrDefault(a => a.Id == addressId)
            ?? throw new DomainException("Endereço não encontrado.");

        foreach (var existing in _addresses)
            existing.UnmarkAsPrimary();

        target.MarkAsPrimary();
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
}
