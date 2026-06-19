using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Store.Application.Abstractions.Auditing;
using Store.Application.Abstractions.Persistence;
using Store.Application.Abstractions.Services;
using Store.Domain.Auditing;

namespace Store.Application.Auditing;

/// <summary>
/// Implementação padrão do <see cref="IAdminAuditLogger"/>. Constrói o
/// <see cref="AdminAuditLog"/> com snapshots do ator (vindos do
/// <see cref="IAdminAuditContext"/>) e o adiciona ao repositório — sem SaveChanges
/// (o handler comita na mesma transação). No-op quando o ator não é admin.
/// </summary>
internal sealed class AdminAuditLogger : IAdminAuditLogger
{
    // Defesa em profundidade: nunca persistir material sensível, mesmo que um
    // objeto before/after/metadata carregue um campo indevido.
    private static readonly Regex SensitiveKey = new(
        "pass|senha|hash|token|secret|segredo|apikey|api_key|authorization|bearer|cvv|pan|cardnumber|card_number|refresh",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private const string Redacted = "***";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IAdminAuditContext _context;
    private readonly IAdminAuditLogRepository _repository;
    private readonly IDateTimeProvider _clock;

    public AdminAuditLogger(
        IAdminAuditContext context,
        IAdminAuditLogRepository repository,
        IDateTimeProvider clock)
    {
        _context = context;
        _repository = repository;
        _clock = clock;
    }

    public Task LogAsync(
        AdminAuditAction action,
        AuditedEntityType entityType,
        string? entityId,
        string? entityDisplayName,
        string description,
        object? before = null,
        object? after = null,
        object? metadata = null,
        CancellationToken cancellationToken = default)
    {
        // Só auditamos ações de usuários administrativos. Cliente/sistema → no-op.
        if (!_context.IsAdmin || _context.AdminUserId is not { } adminId || _context.Role is not { } role)
            return Task.CompletedTask;

        var log = new AdminAuditLog(
            adminUserId: adminId,
            adminUserNameSnapshot: _context.Name ?? string.Empty,
            adminUserEmailSnapshot: _context.Email ?? string.Empty,
            adminRoleSnapshot: role,
            action: action,
            entityType: entityType,
            entityId: entityId,
            entityDisplayNameSnapshot: entityDisplayName,
            description: description,
            beforeJson: Serialize(before),
            afterJson: Serialize(after),
            metadataJson: Serialize(metadata),
            ipAddress: _context.IpAddress,
            userAgent: _context.UserAgent,
            correlationId: _context.CorrelationId,
            now: _clock.UtcNow);

        _repository.Add(log);
        return Task.CompletedTask;
    }

    private static string? Serialize(object? value)
    {
        if (value is null) return null;
        var node = JsonSerializer.SerializeToNode(value, SerializerOptions);
        if (node is null) return null;
        Redact(node);
        return node.ToJsonString(SerializerOptions);
    }

    private static void Redact(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(kv => kv.Key).ToList())
                {
                    if (SensitiveKey.IsMatch(key))
                    {
                        obj[key] = Redacted;
                    }
                    else if (obj[key] is { } child)
                    {
                        Redact(child);
                    }
                }
                break;
            case JsonArray arr:
                foreach (var item in arr)
                    if (item is not null) Redact(item);
                break;
        }
    }
}
