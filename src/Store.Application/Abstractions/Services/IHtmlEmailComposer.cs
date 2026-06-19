using Store.Application.Notifications;

namespace Store.Application.Abstractions.Services;

/// <summary>
/// Compõe o HTML final de um e-mail: renderiza o fragmento de conteúdo do
/// template (placeholders <c>{chave}</c>, com escaping de segurança) e o
/// envolve no layout mestre white-label, injetando a identidade visual da loja
/// (<c>StoreBranding</c>). O resultado é um HTML pronto para o provider.
///
/// Separado de <see cref="IEmailTemplateRenderer"/> (usado para
/// assunto/texto-plano) porque o HTML precisa de escaping, condicionais e do
/// wrapping de layout.
/// </summary>
public interface IHtmlEmailComposer
{
    /// <summary>
    /// Renderiza <paramref name="contentTemplate"/> com o <paramref name="model"/>
    /// e devolve o documento HTML completo (layout + conteúdo + marca).
    /// </summary>
    /// <param name="title">Título usado no &lt;title&gt; e no preheader.</param>
    /// <param name="branding">Marca efetiva (admin + defaults) a aplicar no layout.</param>
    string Compose(string contentTemplate, IReadOnlyDictionary<string, string> model, string title, StoreBrandingOptions branding);

    /// <summary>Versão texto-plano equivalente, com cabeçalho/rodapé de marca.</summary>
    string ComposeText(string renderedText, StoreBrandingOptions branding);
}
