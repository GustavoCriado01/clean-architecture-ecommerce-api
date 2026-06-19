using System.Text.RegularExpressions;
using Store.Application.Abstractions.Services;

namespace Store.Infrastructure.Email;

/// <summary>
/// Renderer simples baseado em regex. Substitui ocorrências de
/// <c>{chave}</c> pelo valor correspondente em <c>model</c>. Placeholders sem
/// correspondência permanecem como estão (não lançam exceção) para evitar
/// quebra silenciosa em produção quando um campo opcional não foi enviado.
/// </summary>
internal sealed partial class EmailTemplateRenderer : IEmailTemplateRenderer
{
    [GeneratedRegex(@"\{(?<key>[a-zA-Z0-9_\-\.]+)\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();

    public string Render(string template, IDictionary<string, string> model)
    {
        if (string.IsNullOrEmpty(template) || model.Count == 0) return template;

        return PlaceholderRegex().Replace(template, match =>
        {
            var key = match.Groups["key"].Value;
            return model.TryGetValue(key, out var value) ? value : match.Value;
        });
    }
}
