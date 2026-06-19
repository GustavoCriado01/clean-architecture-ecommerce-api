namespace Store.Application.FeatureFlags.Dtos;

/// <summary>Flag operacional para o painel Admin (ADR-046).</summary>
public sealed record FeatureFlagDto(
    string Key,
    string Name,
    string Description,
    string Category,
    bool IsEnabled,
    bool DefaultValue,
    bool IsCritical,
    bool RequiresReasonToChange,
    /// <summary>
    /// False quando a flag está no catálogo mas ainda não tem efeito real nesta versão
    /// (ADR-048). O Admin mostra "Planejada/Futuro" e desabilita o toggle.
    /// </summary>
    bool IsImplemented,
    DateTime? LastChangedAt,
    Guid? LastChangedByAdminUserId,
    string? LastChangeReason);
