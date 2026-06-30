using System.Text.RegularExpressions;
using Store.Domain.Common;
using Store.Domain.Exceptions;

namespace Store.Domain.Settings;

/// <summary>
/// Identidade visual <b>white-label</b> da loja, persistida e editável pelo
/// admin. Linha única (singleton) identificada por <see cref="WellKnownId"/> —
/// a ausência da linha significa "tudo nos defaults neutros".
///
/// Todos os campos são opcionais. As invariantes garantem apenas que valores
/// preenchidos sejam válidos (cor hex, URL http(s)); a aplicação dos defaults
/// fica a cargo da camada de e-mail.
/// </summary>
public sealed class StoreSettings : Entity
{
    public static readonly Guid WellKnownId = new("5e771a9c-0000-4000-8000-000000000001");

    public string? StoreName { get; private set; }
    // Logo e banner da home são geridos por upload (não pelo formulário de texto).
    public string? LogoUrl { get; private set; }
    public string? LogoStorageKey { get; private set; }
    public string? HomeHeroImageUrl { get; private set; }
    public string? HomeHeroStorageKey { get; private set; }
    public string? PrimaryColor { get; private set; }
    public string? SecondaryColor { get; private set; }
    public string? SupportEmail { get; private set; }
    public string? SupportPhone { get; private set; }
    public string? WebsiteUrl { get; private set; }

    // ---- Conteúdo da vitrine (editável pelo admin na tela Identidade) ----
    /// <summary>Exibir a faixa de aviso no topo do storefront.</summary>
    public bool AnnouncementEnabled { get; private set; } = true;
    /// <summary>Mensagem da faixa; vazio = storefront usa as mensagens default.</summary>
    public string? AnnouncementText { get; private set; }
    /// <summary>Nº máximo de parcelas sem juros exibido na vitrine (1..12).</summary>
    public int MaxInterestFreeInstallments { get; private set; } = 10;
    /// <summary>Exibir o preço à vista no Pix.</summary>
    public bool ShowPixPrice { get; private set; } = true;
    /// <summary>Percentual de desconto no Pix (0..100).</summary>
    public int PixDiscountPercent { get; private set; } = 5;

    public DateTime UpdatedAt { get; private set; }

    private StoreSettings() { }

    public StoreSettings(DateTime now) : base(WellKnownId)
    {
        UpdatedAt = now;
    }

    /// <summary>
    /// Atualiza os campos textuais da identidade. Logo e banner da home NÃO são
    /// tocados aqui — são geridos pelos métodos de asset (upload/remoção).
    /// </summary>
    public void Update(
        string? storeName,
        string? primaryColor,
        string? secondaryColor,
        string? supportEmail,
        string? supportPhone,
        string? websiteUrl,
        DateTime now)
    {
        StoreName = Clean(storeName);
        PrimaryColor = ValidateColor(primaryColor);
        SecondaryColor = ValidateColor(secondaryColor);
        SupportEmail = Clean(supportEmail);
        SupportPhone = Clean(supportPhone);
        WebsiteUrl = ValidateUrl(websiteUrl);
        UpdatedAt = now;
    }

    /// <summary>
    /// Configura o conteúdo editável da vitrine: faixa de aviso e regras de
    /// parcelamento/Pix exibidas no card e na PDP. Invariantes de faixa
    /// (1..12 parcelas, 0..100% de desconto) são protegidas aqui.
    /// </summary>
    public void ConfigureStorefront(
        bool announcementEnabled,
        string? announcementText,
        int maxInterestFreeInstallments,
        bool showPixPrice,
        int pixDiscountPercent,
        DateTime now)
    {
        if (maxInterestFreeInstallments is < 1 or > 12)
            throw new DomainException("Parcelas sem juros deve estar entre 1 e 12.");
        if (pixDiscountPercent is < 0 or > 100)
            throw new DomainException("Desconto do Pix deve estar entre 0 e 100%.");

        AnnouncementEnabled = announcementEnabled;
        AnnouncementText = Clean(announcementText);
        MaxInterestFreeInstallments = maxInterestFreeInstallments;
        ShowPixPrice = showPixPrice;
        PixDiscountPercent = pixDiscountPercent;
        UpdatedAt = now;
    }

    /// <summary>Define a logo após upload (URL pública + storage key).</summary>
    public void SetLogo(string url, string storageKey, DateTime now)
    {
        LogoUrl = RequireUrl(url);
        LogoStorageKey = RequireKey(storageKey);
        UpdatedAt = now;
    }

    public void ClearLogo(DateTime now)
    {
        LogoUrl = null;
        LogoStorageKey = null;
        UpdatedAt = now;
    }

    /// <summary>Define o banner da home após upload (URL pública + storage key).</summary>
    public void SetHomeHero(string url, string storageKey, DateTime now)
    {
        HomeHeroImageUrl = RequireUrl(url);
        HomeHeroStorageKey = RequireKey(storageKey);
        UpdatedAt = now;
    }

    public void ClearHomeHero(DateTime now)
    {
        HomeHeroImageUrl = null;
        HomeHeroStorageKey = null;
        UpdatedAt = now;
    }

    private static string RequireUrl(string url)
        => ValidateUrl(url) ?? throw new DomainException("URL do asset é obrigatória.");

    private static string RequireKey(string key)
        => string.IsNullOrWhiteSpace(key)
            ? throw new DomainException("Storage key do asset é obrigatória.")
            : key.Trim();

    private static readonly Regex HexColor =
        new(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$", RegexOptions.Compiled);

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? ValidateColor(string? value)
    {
        var v = Clean(value);
        if (v is null) return null;
        if (!HexColor.IsMatch(v))
            throw new DomainException($"Cor inválida: '{v}'. Use hex (#rgb ou #rrggbb).");
        return v;
    }

    private static string? ValidateUrl(string? value)
    {
        var v = Clean(value);
        if (v is null) return null;
        var ok = v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!ok) throw new DomainException($"URL inválida: '{v}'. Use http(s)://.");
        return v.TrimEnd('/');
    }
}
