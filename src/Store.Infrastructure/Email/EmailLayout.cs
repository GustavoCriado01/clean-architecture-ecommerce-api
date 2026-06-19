namespace Store.Infrastructure.Email;

/// <summary>
/// Layout mestre dos e-mails transacionais. HTML "à prova de cliente": tabelas
/// para estrutura, CSS inline, largura máxima 600px, compatível com Gmail,
/// Outlook (incl. desktop/Word engine), Apple Mail e mobile. Nenhuma imagem
/// externa é embutida — apenas a logo dinâmica opcional ({{logoUrl}}), cores e
/// tipografia. Funciona offline.
///
/// Slots <c>{{...}}</c> resolvidos pelo <see cref="HtmlEmailComposer"/>:
/// storeName, logoUrl, primaryColor, secondaryColor, supportEmail,
/// supportPhone, websiteUrl, year, title, preview, content.
/// Condicionais suportadas: <c>{{#if chave}}...{{/if}}</c> e
/// <c>{{#unless chave}}...{{/if}}</c>.
/// </summary>
internal static class EmailLayout
{
    public const string Html =
        """
        <!DOCTYPE html>
        <html lang="pt-BR" xmlns="http://www.w3.org/1999/xhtml">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1.0">
          <meta http-equiv="X-UA-Compatible" content="IE=edge">
          <meta name="x-apple-disable-message-reformatting">
          <meta name="color-scheme" content="light only">
          <meta name="supported-color-schemes" content="light only">
          <title>{{title}}</title>
          <!--[if mso]>
          <style type="text/css">
            table, td, div, h1, p { font-family: Arial, Helvetica, sans-serif !important; }
          </style>
          <![endif]-->
          <style type="text/css">
            html, body { margin: 0 !important; padding: 0 !important; height: 100% !important; width: 100% !important; }
            * { -ms-text-size-adjust: 100%; -webkit-text-size-adjust: 100%; }
            table, td { mso-table-lspace: 0pt; mso-table-rspace: 0pt; border-collapse: collapse; }
            img { -ms-interpolation-mode: bicubic; border: 0; height: auto; line-height: 100%; outline: none; text-decoration: none; }
            a { text-decoration: none; }
            @media only screen and (max-width: 600px) {
              .sm-w-full { width: 100% !important; }
              .sm-px { padding-left: 20px !important; padding-right: 20px !important; }
              .sm-py { padding-top: 24px !important; padding-bottom: 24px !important; }
              .sm-stack { display: block !important; width: 100% !important; }
            }
          </style>
        </head>
        <body style="margin:0; padding:0; width:100%; background-color:#f1f5f9; -webkit-font-smoothing:antialiased; font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;">
          <div style="display:none; max-height:0; overflow:hidden; mso-hide:all; font-size:1px; line-height:1px; color:#f1f5f9;">{{preview}}&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;</div>
          <div role="article" aria-roledescription="email" aria-label="{{title}}" lang="pt-BR">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#f1f5f9;">
            <tr>
              <td align="center" style="padding:32px 12px;">
                <table role="presentation" class="sm-w-full" width="600" cellpadding="0" cellspacing="0" style="width:600px; max-width:600px; background-color:#ffffff; border-radius:14px; overflow:hidden; box-shadow:0 1px 3px rgba(15,23,42,0.08); border:1px solid #e5e7eb;">
                  <tr>
                    <td style="height:4px; background-color:{{primaryColor}}; font-size:0; line-height:0;">&nbsp;</td>
                  </tr>
                  <tr>
                    <td class="sm-px" style="padding:24px 32px; border-bottom:1px solid #eef2f7;">
                      {{#if logoUrl}}<img src="{{logoUrl}}" alt="{{storeName}}" height="36" style="display:block; max-height:36px; height:36px; width:auto;">{{/if}}
                      {{#unless logoUrl}}<span style="font-size:20px; font-weight:700; letter-spacing:-0.02em; color:{{secondaryColor}};">{{storeName}}</span>{{/unless}}
                    </td>
                  </tr>
                  <tr>
                    <td class="sm-px sm-py" style="padding:36px 32px;">
                      {{content}}
                    </td>
                  </tr>
                  <tr>
                    <td class="sm-px" style="padding:24px 32px 28px; border-top:1px solid #eef2f7; color:#94a3b8; font-size:12px; line-height:1.6;">
                      {{#if supportEmail}}<div>Precisa de ajuda? Fale com <a href="mailto:{{supportEmail}}" style="color:{{primaryColor}};">{{supportEmail}}</a>{{#if supportPhone}} · {{supportPhone}}{{/if}}</div>{{/if}}
                      {{#unless supportEmail}}{{#if supportPhone}}<div>Precisa de ajuda? {{supportPhone}}</div>{{/if}}{{/unless}}
                      {{#if websiteUrl}}<div style="margin-top:4px;"><a href="{{websiteUrl}}" style="color:{{primaryColor}};">{{websiteUrl}}</a></div>{{/if}}
                      <div style="margin-top:12px; color:#cbd5e1;">Este é um e-mail automático. Não responda esta mensagem.</div>
                      <div style="margin-top:4px; color:#cbd5e1;">&copy; {{year}} {{storeName}}.</div>
                    </td>
                  </tr>
                </table>
                <table role="presentation" class="sm-w-full" width="600" cellpadding="0" cellspacing="0" style="width:600px; max-width:600px;">
                  <tr><td style="padding:16px 32px; text-align:center; color:#cbd5e1; font-size:11px;">{{storeName}}</td></tr>
                </table>
              </td>
            </tr>
          </table>
          </div>
        </body>
        </html>
        """;

    /// <summary>
    /// Cabeçalho/rodapé do equivalente texto-plano. <c>{{content}}</c> recebe o
    /// corpo já renderizado.
    /// </summary>
    public const string Text =
        """
        {{storeName}}
        ====================================

        {{content}}

        ------------------------------------
        {{#if supportEmail}}Ajuda: {{supportEmail}}{{#if supportPhone}} | {{supportPhone}}{{/if}}
        {{/if}}{{#if websiteUrl}}{{websiteUrl}}
        {{/if}}Este é um e-mail automático. Não responda esta mensagem.
        (c) {{year}} {{storeName}}
        """;
}
