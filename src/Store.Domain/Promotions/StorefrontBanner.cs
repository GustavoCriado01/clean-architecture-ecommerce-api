using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Promotions;

/// <summary>
/// Banner editável da vitrine (módulo Promoções). Cobre o carrossel da home
/// (<see cref="BannerPlacement.Hero"/>), as faixas promocionais
/// (<see cref="BannerPlacement.PromoStrip"/>) e o modal temporizado
/// (<see cref="BannerPlacement.Modal"/>). A imagem é gerida por upload (URL +
/// storage key), como os assets da loja. A janela de exibição é opcional
/// (<see cref="StartsAt"/>/<see cref="EndsAt"/>); <see cref="IsActiveAt"/> resolve
/// a visibilidade efetiva.
/// </summary>
public sealed class StorefrontBanner : Entity
{
    public const int DefaultModalDelaySeconds = 20;

    public BannerPlacement Placement { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Subtitle { get; private set; }
    public string? CtaLabel { get; private set; }
    public string? CtaUrl { get; private set; }
    public string? ImageUrl { get; private set; }
    public string? ImageStorageKey { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsEnabled { get; private set; }
    public DateTime? StartsAt { get; private set; }
    public DateTime? EndsAt { get; private set; }
    /// <summary>Atraso, em segundos, antes de exibir o modal (só para Placement=Modal).</summary>
    public int? ModalDelaySeconds { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    private StorefrontBanner() { }

    public StorefrontBanner(
        BannerPlacement placement,
        string title,
        string? subtitle,
        string? ctaLabel,
        string? ctaUrl,
        int sortOrder,
        bool isEnabled,
        DateTime? startsAt,
        DateTime? endsAt,
        int? modalDelaySeconds,
        DateTime now)
    {
        Placement = placement;
        CreatedAt = now;
        Apply(title, subtitle, ctaLabel, ctaUrl, sortOrder, isEnabled, startsAt, endsAt, modalDelaySeconds, now);
    }

    public void Update(
        string title,
        string? subtitle,
        string? ctaLabel,
        string? ctaUrl,
        int sortOrder,
        bool isEnabled,
        DateTime? startsAt,
        DateTime? endsAt,
        int? modalDelaySeconds,
        DateTime now)
        => Apply(title, subtitle, ctaLabel, ctaUrl, sortOrder, isEnabled, startsAt, endsAt, modalDelaySeconds, now);

    private void Apply(
        string title,
        string? subtitle,
        string? ctaLabel,
        string? ctaUrl,
        int sortOrder,
        bool isEnabled,
        DateTime? startsAt,
        DateTime? endsAt,
        int? modalDelaySeconds,
        DateTime now)
    {
        var cleanTitle = Clean(title) ?? throw new DomainException("Título do banner é obrigatório.");
        if (cleanTitle.Length > 150) throw new DomainException("Título excede 150 caracteres.");
        if (sortOrder < 0) throw new DomainException("Ordem não pode ser negativa.");
        if (startsAt is not null && endsAt is not null && startsAt >= endsAt)
            throw new DomainException("Início deve ser anterior ao fim.");

        Title = cleanTitle;
        Subtitle = LimitedClean(subtitle, 300, "Subtítulo");
        CtaLabel = LimitedClean(ctaLabel, 60, "Texto do botão");
        CtaUrl = ValidateLink(ctaUrl);
        SortOrder = sortOrder;
        IsEnabled = isEnabled;
        StartsAt = startsAt;
        EndsAt = endsAt;
        ModalDelaySeconds = Placement == BannerPlacement.Modal
            ? NormalizeDelay(modalDelaySeconds)
            : null;
        UpdatedAt = now;
    }

    public void SetImage(string url, string storageKey, DateTime now)
    {
        ImageUrl = string.IsNullOrWhiteSpace(url) ? throw new DomainException("URL da imagem é obrigatória.") : url.Trim();
        ImageStorageKey = string.IsNullOrWhiteSpace(storageKey) ? throw new DomainException("Storage key é obrigatória.") : storageKey.Trim();
        UpdatedAt = now;
    }

    public void ClearImage(DateTime now)
    {
        ImageUrl = null;
        ImageStorageKey = null;
        UpdatedAt = now;
    }

    /// <summary>Visível agora: habilitado e dentro da janela (limites opcionais).</summary>
    public bool IsActiveAt(DateTime now)
        => IsEnabled
        && (StartsAt is null || now >= StartsAt)
        && (EndsAt is null || now <= EndsAt);

    private static int NormalizeDelay(int? value)
    {
        var v = value ?? DefaultModalDelaySeconds;
        if (v < 0) throw new DomainException("Atraso do modal não pode ser negativo.");
        if (v > 600) throw new DomainException("Atraso do modal excede 600s.");
        return v;
    }

    private static string? ValidateLink(string? value)
    {
        var v = Clean(value);
        if (v is null) return null;
        var ok = v.StartsWith('/')
            || v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!ok) throw new DomainException("Link deve ser interno (/...) ou http(s)://.");
        if (v.Length > 2048) throw new DomainException("Link excede 2048 caracteres.");
        return v;
    }

    private static string? LimitedClean(string? value, int max, string field)
    {
        var v = Clean(value);
        if (v is not null && v.Length > max) throw new DomainException($"{field} excede {max} caracteres.");
        return v;
    }

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
