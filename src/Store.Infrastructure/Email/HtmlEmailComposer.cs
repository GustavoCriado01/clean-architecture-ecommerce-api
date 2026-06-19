using System.Net;
using System.Text.RegularExpressions;
using Store.Application.Abstractions.Services;
using Store.Application.Notifications;

namespace Store.Infrastructure.Email;

/// <summary>
/// Renderiza o fragmento de conteúdo de um template e o envolve no
/// <see cref="EmailLayout"/>, injetando a marca (<see cref="StoreBrandingOptions"/>).
///
/// Mini-engine (sem dependências externas) com três operações:
/// <list type="bullet">
///   <item>Condicionais <c>{{#if chave}}…{{/if}}</c> / <c>{{#unless chave}}…{{/if}}</c>
///   (aninháveis), avaliadas por presença + não-vazio no modelo.</item>
///   <item>Slots de layout <c>{{slot}}</c> — substituídos <b>raw</b>, restritos a
///   uma whitelist de chaves de marca/estrutura já saneadas.</item>
///   <item>Placeholders de conteúdo <c>{chave}</c> — <b>HTML-escapados</b> por
///   padrão (anti-XSS). Chaves terminadas em <c>Html</c> são injetadas raw
///   (HTML controlado pela própria aplicação, ex.: tabelas de relatório).</item>
/// </list>
/// </summary>
internal sealed partial class HtmlEmailComposer : IHtmlEmailComposer
{
    private readonly IDateTimeProvider _clock;

    public HtmlEmailComposer(IDateTimeProvider clock)
    {
        _clock = clock;
    }

    // Slots {{...}} permitidos no layout/conteúdo. Tudo fora disso é removido,
    // impedindo que dados de payload sejam injetados raw (sem escaping).
    private static readonly HashSet<string> SlotWhitelist = new(StringComparer.OrdinalIgnoreCase)
    {
        "storeName", "logoUrl", "primaryColor", "secondaryColor",
        "supportEmail", "supportPhone", "websiteUrl", "year",
        "title", "preview", "content",
    };

    [GeneratedRegex(@"\{\{#(?<kind>if|unless)\s+(?<key>[a-zA-Z0-9_]+)\}\}(?<body>(?:(?!\{\{#if|\{\{#unless|\{\{/if\}\}|\{\{/unless\}\}).)*)\{\{/\k<kind>\}\}", RegexOptions.Singleline)]
    private static partial Regex ConditionalRegex();

    [GeneratedRegex(@"\{\{\s*(?<key>[a-zA-Z0-9_]+)\s*\}\}")]
    private static partial Regex SlotRegex();

    [GeneratedRegex(@"\{(?<key>[a-zA-Z0-9_\-\.]+)\}")]
    private static partial Regex PlaceholderRegex();

    public string Compose(string contentTemplate, IReadOnlyDictionary<string, string> model, string title, StoreBrandingOptions branding)
    {
        // Valores para condicionais/truthiness (marca + payload, marca tem precedência).
        var values = BuildValues(model, branding);

        // Slots raw saneados (marca/estrutura). Payload NUNCA entra como slot raw.
        var slots = BuildSlots(values, title);

        // 1) Renderiza o conteúdo: condicionais + slots de marca + placeholders escapados.
        var content = ResolveConditionals(contentTemplate, values);
        content = ResolveSlots(content, slots);
        content = ResolvePlaceholders(content, model);

        // 2) Envolve no layout (somente condicionais + slots; sem placeholders {x}
        //    para não tocar no CSS inline do layout).
        slots["content"] = content;
        var html = ResolveConditionals(EmailLayout.Html, values);
        html = ResolveSlots(html, slots);
        return html;
    }

    public string ComposeText(string renderedText, StoreBrandingOptions branding)
    {
        var values = BuildValues(EmptyModel, branding);
        var slots = BuildSlots(values, title: string.Empty);
        slots["content"] = renderedText;
        var text = ResolveConditionals(EmailLayout.Text, values);
        return ResolveSlots(text, slots);
    }

    private static readonly Dictionary<string, string> EmptyModel = new();

    private Dictionary<string, string> BuildValues(IReadOnlyDictionary<string, string> model, StoreBrandingOptions branding)
    {
        var b = branding.Normalized();
        var values = new Dictionary<string, string>(model, StringComparer.OrdinalIgnoreCase)
        {
            ["storeName"] = b.StoreName!,
            ["primaryColor"] = b.PrimaryColor!,
            ["secondaryColor"] = b.SecondaryColor!,
            ["year"] = _clock.UtcNow.Year.ToString(),
        };
        // Opcionais: presentes apenas se configurados (controla {{#if}}).
        SetOptional(values, "logoUrl", b.LogoUrl);
        SetOptional(values, "supportEmail", b.SupportEmail);
        SetOptional(values, "supportPhone", b.SupportPhone);
        SetOptional(values, "websiteUrl", b.WebsiteUrl);
        return values;
    }

    private static void SetOptional(Dictionary<string, string> values, string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) values.Remove(key);
        else values[key] = value;
    }

    /// <summary>Saneia os slots de marca para injeção raw segura.</summary>
    private static Dictionary<string, string> BuildSlots(Dictionary<string, string> values, string title)
    {
        var slots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["storeName"] = HtmlEscape(values["storeName"]),
            ["primaryColor"] = values["primaryColor"], // já validado como hex
            ["secondaryColor"] = values["secondaryColor"],
            ["year"] = values["year"],
            ["title"] = HtmlEscape(title),
            ["preview"] = HtmlEscape(title),
        };
        if (values.TryGetValue("logoUrl", out var logo)) slots["logoUrl"] = AttributeEscape(logo);
        if (values.TryGetValue("websiteUrl", out var site)) slots["websiteUrl"] = AttributeEscape(site);
        if (values.TryGetValue("supportEmail", out var mail)) slots["supportEmail"] = HtmlEscape(mail);
        if (values.TryGetValue("supportPhone", out var phone)) slots["supportPhone"] = HtmlEscape(phone);
        return slots;
    }

    private static string ResolveConditionals(string input, IReadOnlyDictionary<string, string> values)
    {
        // Resolve de dentro para fora (o regex casa apenas blocos sem aninhamento),
        // repetindo até estabilizar.
        string previous;
        var current = input;
        do
        {
            previous = current;
            current = ConditionalRegex().Replace(current, m =>
            {
                var present = values.TryGetValue(m.Groups["key"].Value, out var v) && !string.IsNullOrWhiteSpace(v);
                var show = m.Groups["kind"].Value == "if" ? present : !present;
                return show ? m.Groups["body"].Value : string.Empty;
            });
        }
        while (!ReferenceEquals(previous, current) && previous != current);
        return current;
    }

    private static string ResolveSlots(string input, IReadOnlyDictionary<string, string> slots)
    {
        return SlotRegex().Replace(input, m =>
        {
            var key = m.Groups["key"].Value;
            if (!SlotWhitelist.Contains(key)) return string.Empty; // nunca vaza chave desconhecida
            return slots.TryGetValue(key, out var v) ? v : string.Empty;
        });
    }

    private static string ResolvePlaceholders(string input, IReadOnlyDictionary<string, string> model)
    {
        return PlaceholderRegex().Replace(input, m =>
        {
            var key = m.Groups["key"].Value;
            if (!model.TryGetValue(key, out var value)) return string.Empty; // sem vazar {chave}
            // Convenção: chaves *Html carregam HTML controlado pela app (relatórios).
            return key.EndsWith("Html", StringComparison.OrdinalIgnoreCase) ? value : HtmlEscape(value);
        });
    }

    private static string HtmlEscape(string value) => WebUtility.HtmlEncode(value);

    private static string AttributeEscape(string value) =>
        value.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
}
