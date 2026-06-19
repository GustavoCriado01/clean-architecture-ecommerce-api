using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Configuration;

/// <summary>
/// Flag operacional / kill switch (ADR-046). Permite ligar/desligar comportamentos
/// críticos do e-commerce em runtime, pelo Admin, sem deploy. O appsettings define o
/// default/bootstrap; o valor persistido aqui é o controle operacional (vence o default).
///
/// Distinta de configuração técnica (timeouts, chaves, modos de provider): a flag é
/// uma chave booleana de OPERAÇÃO, com auditoria e — quando crítica — motivo obrigatório.
/// </summary>
public sealed class FeatureFlag : AggregateRoot
{
    public string Key { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public FeatureFlagCategory Category { get; private set; }
    public bool IsEnabled { get; private set; }
    /// <summary>Valor padrão (bootstrap/appsettings) — usado como referência e em reset futuro.</summary>
    public bool DefaultValue { get; private set; }
    /// <summary>Flag crítica: alteração exige motivo e gera alerta operacional ao desligar.</summary>
    public bool IsCritical { get; private set; }
    /// <summary>Exige motivo para alterar (sempre true para críticas; pode valer p/ outras).</summary>
    public bool RequiresReasonToChange { get; private set; }

    public DateTime? LastChangedAt { get; private set; }
    public Guid? LastChangedByAdminUserId { get; private set; }
    public string? LastChangeReason { get; private set; }
    public string? MetadataJson { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private FeatureFlag() { }

    public FeatureFlag(
        string key,
        string name,
        string description,
        FeatureFlagCategory category,
        bool defaultValue,
        bool isCritical,
        bool requiresReasonToChange,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new DomainException("Chave da flag é obrigatória.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Nome da flag é obrigatório.");

        Key = key.Trim();
        Name = name.Trim();
        Description = description?.Trim() ?? string.Empty;
        Category = category;
        DefaultValue = defaultValue;
        IsEnabled = defaultValue;
        IsCritical = isCritical;
        RequiresReasonToChange = requiresReasonToChange || isCritical;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>
    /// Altera o estado da flag. Idempotente: se o valor não muda, não exige motivo nem
    /// reescreve a trilha. Crítica/`RequiresReasonToChange` exige motivo. Retorna se houve mudança.
    /// </summary>
    public bool Change(bool enabled, string? reason, Guid adminUserId, DateTime now)
    {
        if (adminUserId == Guid.Empty) throw new DomainException("Administrador é obrigatório.");
        if (IsEnabled == enabled) return false; // no-op idempotente

        if (RequiresReasonToChange && string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Informe o motivo para alterar esta flag.");

        IsEnabled = enabled;
        LastChangedAt = now;
        LastChangedByAdminUserId = adminUserId;
        LastChangeReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        UpdatedAt = now;
        return true;
    }

    /// <summary>
    /// Sincroniza metadados de catálogo (nome/descrição/categoria/criticidade/default)
    /// no seed/bootstrap, SEM tocar no valor operacional (<see cref="IsEnabled"/>) já
    /// definido pelo Admin. Mantém o catálogo atualizado entre versões.
    /// </summary>
    public void SyncCatalog(
        string name,
        string description,
        FeatureFlagCategory category,
        bool defaultValue,
        bool isCritical,
        bool requiresReasonToChange,
        DateTime now)
    {
        Name = string.IsNullOrWhiteSpace(name) ? Name : name.Trim();
        Description = description?.Trim() ?? string.Empty;
        Category = category;
        DefaultValue = defaultValue;
        IsCritical = isCritical;
        RequiresReasonToChange = requiresReasonToChange || isCritical;
        UpdatedAt = now;
    }
}
