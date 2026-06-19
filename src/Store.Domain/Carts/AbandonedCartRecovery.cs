using System.Security.Cryptography;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Carts;

/// <summary>
/// Registro (agregado próprio) de uma tentativa de recuperação de carrinho
/// abandonado. Mantido separado do <see cref="Cart"/> para preservar histórico,
/// não poluir o carrinho e permitir evolução (métricas, sequências) sem alterar
/// o fluxo de compra.
///
/// <para>Segurança/LGPD: o token de recuperação <b>nunca</b> é persistido em
/// claro — guardamos apenas o hash SHA-256 (<see cref="TokenHash"/>). O plaintext
/// só existe no momento da criação (retornado para ir ao e-mail) e é reconstruído
/// pelo cliente ao clicar no link. O token é opaco (sem dados pessoais) e
/// expira (<see cref="ExpiresAt"/>).</para>
/// </summary>
public sealed class AbandonedCartRecovery : AggregateRoot
{
    public Guid CartId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string Email { get; private set; } = null!;
    public AbandonedCartRecoveryStatus Status { get; private set; }

    /// <summary>Hash SHA-256 (hex) do token de recuperação. Nunca o plaintext.</summary>
    public string TokenHash { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }
    public DateTime? ClickedAt { get; private set; }
    public DateTime? RecoveredAt { get; private set; }
    public Guid? RecoveredOrderId { get; private set; }

    public int AttemptCount { get; private set; }
    public DateTime? LastAttemptAt { get; private set; }
    public string? FailureReason { get; private set; }

    private AbandonedCartRecovery() { }

    /// <summary>
    /// Cria uma recuperação em estado <see cref="AbandonedCartRecoveryStatus.Pending"/>
    /// gerando um token de recuperação seguro. Retorna a entidade e o
    /// <b>plaintext</b> do token (que deve seguir no e-mail e nunca ser persistido).
    /// </summary>
    public static (AbandonedCartRecovery Recovery, string PlainToken) Create(
        Guid cartId,
        Guid customerId,
        string email,
        DateTime now,
        TimeSpan tokenLifetime)
    {
        if (cartId == Guid.Empty) throw new DomainException("Carrinho é obrigatório.");
        if (customerId == Guid.Empty) throw new DomainException("Cliente é obrigatório.");
        if (string.IsNullOrWhiteSpace(email)) throw new DomainException("E-mail é obrigatório.");
        if (tokenLifetime <= TimeSpan.Zero) throw new DomainException("Validade do token deve ser positiva.");

        var plainToken = GenerateToken();
        var recovery = new AbandonedCartRecovery
        {
            CartId = cartId,
            CustomerId = customerId,
            Email = email.Trim(),
            Status = AbandonedCartRecoveryStatus.Pending,
            TokenHash = HashToken(plainToken),
            ExpiresAt = now.Add(tokenLifetime),
            CreatedAt = now,
            UpdatedAt = now,
            AttemptCount = 0,
        };
        return (recovery, plainToken);
    }

    /// <summary>Marca o e-mail como enviado (enfileirado com sucesso).</summary>
    public void MarkSent(DateTime now)
    {
        if (Status != AbandonedCartRecoveryStatus.Pending)
            throw new DomainException("Só é possível marcar como enviado uma recuperação pendente.");
        Status = AbandonedCartRecoveryStatus.Sent;
        SentAt = now;
        AttemptCount++;
        LastAttemptAt = now;
        UpdatedAt = now;
    }

    /// <summary>Registra falha no envio/enfileiramento do e-mail.</summary>
    public void MarkFailed(string reason, DateTime now)
    {
        Status = AbandonedCartRecoveryStatus.Failed;
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Falha não especificada." : reason.Trim();
        AttemptCount++;
        LastAttemptAt = now;
        UpdatedAt = now;
    }

    public bool IsExpired(DateTime now) => now > ExpiresAt;

    /// <summary>
    /// Marca o clique no link de recuperação. Idempotente: preserva o primeiro
    /// <see cref="ClickedAt"/> e nunca regride um registro já convertido.
    /// </summary>
    public void MarkClicked(DateTime now)
    {
        if (Status is AbandonedCartRecoveryStatus.Recovered)
            return;
        if (Status is AbandonedCartRecoveryStatus.Sent)
            Status = AbandonedCartRecoveryStatus.Clicked;
        ClickedAt ??= now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Marca a recuperação como convertida (um pedido foi criado a partir do
    /// carrinho). Idempotente; ignora se já convertido.
    /// </summary>
    public void MarkRecovered(Guid orderId, DateTime now)
    {
        if (orderId == Guid.Empty) throw new DomainException("Pedido é obrigatório.");
        if (Status is AbandonedCartRecoveryStatus.Recovered) return;
        Status = AbandonedCartRecoveryStatus.Recovered;
        RecoveredAt = now;
        RecoveredOrderId = orderId;
        UpdatedAt = now;
    }

    public void MarkExpired(DateTime now)
    {
        Status = AbandonedCartRecoveryStatus.Expired;
        UpdatedAt = now;
    }

    /// <summary>
    /// Gera o hash determinístico (SHA-256, hex maiúsculo) de um token em claro.
    /// Usado tanto na criação quanto na validação do link de recuperação, para
    /// que o lookup seja feito sempre sobre o hash (o plaintext nunca toca o banco).
    /// </summary>
    public static string HashToken(string plainToken)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
            throw new DomainException("Token é obrigatório.");
        var bytes = System.Text.Encoding.UTF8.GetBytes(plainToken.Trim());
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    private static string GenerateToken()
    {
        // 32 bytes (256 bits) de entropia, codificados como base64url (URL-safe,
        // sem padding) — opaco, sem PII, seguro para colar numa query string.
        var raw = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(raw)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
