using Store.Domain.Common;

namespace Store.Domain.Admin;

/// <summary>
/// Registro IMUTÁVEL de um evento de acesso/autenticação administrativa
/// (login ok/falho, conta inativa/bloqueada, 401/403 em rota admin). Separado do
/// <c>AdminAuditLog</c> (ações de negócio): aqui pode não haver ator identificado
/// e o volume é maior. Append-only — sem update/delete.
///
/// <para>Privacidade: o e-mail tentado é gravado <b>mascarado</b> (ex.:
/// <c>a***@dominio.com</c>) e o motivo é um código genérico — nunca detalhamos
/// "senha errada × usuário inexistente".</para>
/// </summary>
public sealed class AdminAccessLog : Entity
{
    public AdminAccessEvent Event { get; private set; }
    public Guid? AdminUserId { get; private set; }
    public string? EmailAttempted { get; private set; }
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public string? ReasonCode { get; private set; }
    public string? Path { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private AdminAccessLog() { }

    public AdminAccessLog(
        AdminAccessEvent @event,
        DateTime createdAt,
        Guid? adminUserId = null,
        string? emailAttempted = null,
        string? ipAddress = null,
        string? userAgent = null,
        string? reasonCode = null,
        string? path = null,
        string? correlationId = null)
    {
        Event = @event;
        CreatedAt = createdAt;
        AdminUserId = adminUserId;
        EmailAttempted = Truncate(emailAttempted, 254);
        IpAddress = Truncate(ipAddress, 64);
        UserAgent = Truncate(userAgent, 512);
        ReasonCode = Truncate(reasonCode, 64);
        Path = Truncate(path, 256);
        CorrelationId = Truncate(correlationId, 128);
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
