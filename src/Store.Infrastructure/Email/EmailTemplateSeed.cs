using System.Linq;

namespace Store.Infrastructure.Email;

/// <summary>
/// Definição estática dos templates iniciais. Cada <see cref="SeedItem.HtmlBody"/>
/// é apenas o <b>fragmento de conteúdo</b> — o cabeçalho/rodapé/marca vêm do
/// <see cref="EmailLayout"/> aplicado pelo <see cref="HtmlEmailComposer"/> no
/// momento do envio. Mantemos os fragmentos white-label (sem marca fixa): cor,
/// nome da loja e contatos chegam por slots <c>{{...}}</c> da marca.
///
/// Placeholders de dados usam <c>{chave}</c> (escapados); blocos opcionais usam
/// <c>{{#if ...}}…{{/if}}</c>. Operação pode editar pelo banco
/// (<c>email_templates</c>) a qualquer momento.
/// </summary>
internal static class EmailTemplateSeed
{
    public sealed record SeedItem(string Key, string Name, string Subject, string HtmlBody, string TextBody);

    // ---- Slots de marca (literais; NÃO usar interpolação $ aqui) -------------
    private const string Primary = "{{primaryColor}}";
    private const string Secondary = "{{secondaryColor}}";

    // ---- Builders de conteúdo (CSS inline, e-mail-safe) ---------------------
    private static string H1(string text) =>
        "<h1 style=\"margin:0 0 14px; font-size:22px; line-height:1.3; font-weight:700; color:" + Secondary + ";\">" + text + "</h1>";

    private static string Lead(string html) =>
        "<p style=\"margin:0 0 22px; font-size:15px; line-height:1.65; color:#475569;\">" + html + "</p>";

    private static string Para(string html) =>
        "<p style=\"margin:0 0 18px; font-size:14px; line-height:1.65; color:#475569;\">" + html + "</p>";

    /// <summary>Card de informações com linhas rótulo/valor.</summary>
    private static string Card(params (string Label, string Value)[] rows)
    {
        var inner = string.Concat(rows.Select(r =>
            "<tr>"
            + "<td style=\"padding:8px 0; font-size:13px; color:#64748b; white-space:nowrap;\">" + r.Label + "</td>"
            + "<td style=\"padding:8px 0; font-size:14px; font-weight:600; color:#0f172a; text-align:right;\">" + r.Value + "</td>"
            + "</tr>"));
        return "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"margin:0 0 24px; background:#f8fafc; border:1px solid #e8edf3; border-radius:10px; padding:8px 18px;\">"
            + inner + "</table>";
    }

    /// <summary>Caixa de código grande (confirmação / reset).</summary>
    private static string CodeBox(string codePlaceholder) =>
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 22px;\"><tr><td align=\"center\" "
        + "style=\"background:#f1f5f9; border:1px dashed #cbd5e1; border-radius:12px; padding:22px 16px; "
        + "font-size:34px; font-weight:700; letter-spacing:10px; color:" + Secondary + "; font-family:'Courier New',monospace;\">"
        + codePlaceholder + "</td></tr></table>";

    /// <summary>Botão CTA "bulletproof" (Outlook-safe), exibido só se o slot existir.</summary>
    private static string Button(string text, string urlSlotKey) =>
        ButtonHref(text, "{{" + urlSlotKey + "}}", urlSlotKey);

    /// <summary>
    /// Botão com href arbitrário (pode compor slots <c>{{...}}</c> + placeholders
    /// <c>{...}</c>), exibido só quando <paramref name="guardKey"/> existe.
    /// </summary>
    private static string ButtonHref(string text, string hrefExpr, string guardKey) =>
        "{{#if " + guardKey + "}}" + ButtonHrefAlways(text, hrefExpr) + "{{/if}}";

    /// <summary>
    /// Botão com href arbitrário, sempre renderizado (sem guard). Útil quando o
    /// href tem fallback embutido: o slot <c>{{websiteUrl}}</c> resolve para
    /// vazio quando não configurado, deixando uma URL relativa válida.
    /// </summary>
    private static string ButtonHrefAlways(string text, string hrefExpr) =>
        // Centralizado: tabela externa 100% com td align=center; botão "bulletproof"
        // com padding generoso, cantos arredondados e sem sublinhado.
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:10px 0 26px;\">"
        + "<tr><td align=\"center\">"
        + "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 auto;\"><tr>"
        + "<td align=\"center\" style=\"border-radius:10px; background:" + Primary + ";\">"
        + "<a href=\"" + hrefExpr + "\" style=\"display:inline-block; padding:14px 40px; font-size:15px; font-weight:600; "
        + "color:#ffffff; text-decoration:none; border-radius:10px; line-height:1.2;\">" + text + "</a>"
        + "</td></tr></table>"
        + "</td></tr></table>";

    /// <summary>Callout colorido (segurança/alerta).</summary>
    private static string Notice(string html, string border, string bg, string fg) =>
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 18px;\"><tr><td "
        + "style=\"background:" + bg + "; border-left:4px solid " + border + "; border-radius:8px; padding:12px 16px; "
        + "font-size:13px; line-height:1.55; color:" + fg + ";\">" + html + "</td></tr></table>";

    private static string SecurityNotice(string html) => Notice(html, "#f59e0b", "#fffbeb", "#92400e");
    private static string WarnNotice(string html) => Notice(html, "#f59e0b", "#fffbeb", "#92400e");

    /// <summary>Barra de progresso textual do pedido.</summary>
    private static string StatusSteps(params (string Label, string State)[] steps)
    {
        var rows = steps.Select(s =>
        {
            var (mark, color, weight) = s.State switch
            {
                "done" => ("&#10003;", "#16a34a", "600"),
                "current" => ("&#9679;", "{{primaryColor}}", "700"),
                _ => ("&#9675;", "#cbd5e1", "400"),
            };
            return "<tr><td style=\"padding:5px 10px 5px 0; font-size:15px; color:" + color + "; width:18px;\">" + mark + "</td>"
                + "<td style=\"padding:5px 0; font-size:14px; font-weight:" + weight + "; color:#334155;\">" + s.Label + "</td></tr>";
        });
        return "<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:4px 0 24px;\">" + string.Concat(rows) + "</table>";
    }

    /// <summary>Subtítulo de seção dentro do conteúdo.</summary>
    private static string SubHeading(string text) =>
        "<p style=\"margin:20px 0 8px; font-size:13px; font-weight:700; color:" + Secondary + ";\">" + text + "</p>";

    /// <summary>Card de totais (placeholders preenchidos pelo OrderEmailModel).</summary>
    private static string TotalsCard()
    {
        string Row(string label, string value, bool strong = false) =>
            "<tr><td style=\"padding:6px 16px; font-size:13px; color:#64748b;\">" + label + "</td>"
            + "<td style=\"padding:6px 16px; font-size:" + (strong ? "15px" : "14px") + "; font-weight:"
            + (strong ? "700" : "600") + "; color:#0f172a; text-align:right;\">" + value + "</td></tr>";
        return "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"margin:0 0 18px; background:#f8fafc; border:1px solid #e8edf3; border-radius:10px; padding:6px 0;\">"
            + Row("Subtotal", "R$ {subtotal}")
            + Row("Frete", "R$ {shipping}")
            + Row("Desconto", "- R$ {discount}")
            + Row("Total", "R$ {total}", strong: true)
            + "</table>";
    }

    /// <summary>Bloco completo: itens + totais + endereço de entrega.</summary>
    private static string OrderDetails() =>
        SubHeading("Itens do pedido") + "{itemsHtml}"
        + TotalsCard()
        + SubHeading("Endereço de entrega") + "{addressHtml}";

    public static IReadOnlyList<SeedItem> All { get; } = BuildAll();

    private static SeedItem[] BuildAll() => new[]
    {
        // ---- Cliente — pedidos -------------------------------------------
        new SeedItem(
            Key: "customer.order.created",
            Name: "Cliente — Pedido realizado",
            Subject: "Pedido {orderNumber} recebido",
            HtmlBody:
                H1("Recebemos seu pedido")
                + Lead("Olá, <strong>{customerName}</strong>! Seu pedido foi registrado com sucesso e já estamos cuidando de tudo.")
                + Card(("Pedido", "{orderNumber}"), ("Data", "{date}"), ("Itens", "{itemCount}"))
                + OrderDetails()
                + Button("Acompanhar pedido", "websiteUrl"),
            TextBody:
                "Recebemos seu pedido\n\nOlá, {customerName}!\nSeu pedido foi registrado com sucesso.\n\nPedido: {orderNumber}\nData: {date}\n\nItens ({itemCount}):\n{itemsText}\n\nSubtotal: R$ {subtotal}\nFrete: R$ {shipping}\nDesconto: R$ {discount}\nTotal: R$ {total}\n\nEntrega:\n{addressText}"),

        new SeedItem(
            Key: "customer.order.payment_confirmed",
            Name: "Cliente — Pagamento confirmado",
            Subject: "Pagamento confirmado — pedido {orderNumber}",
            HtmlBody:
                H1("Pagamento confirmado")
                + Lead("Boas notícias, <strong>{customerName}</strong>! Confirmamos o pagamento do seu pedido.")
                + Card(("Pedido", "{orderNumber}"), ("Data", "{date}"), ("Valor confirmado", "R$ {total}"))
                + SubHeading("Resumo do pedido") + "{itemsHtml}"
                + TotalsCard()
                + Button("Ver pedido", "websiteUrl"),
            TextBody:
                "Pagamento confirmado\n\nOlá, {customerName}!\nConfirmamos o pagamento do seu pedido.\n\nPedido: {orderNumber}\nValor confirmado: R$ {total}\n\nResumo:\n{itemsText}\n\nSubtotal: R$ {subtotal}\nFrete: R$ {shipping}\nDesconto: R$ {discount}\nTotal: R$ {total}"),

        new SeedItem(
            Key: "customer.order.preparing",
            Name: "Cliente — Pedido em preparação",
            Subject: "Pedido {orderNumber} em preparação",
            HtmlBody:
                H1("Seu pedido está sendo preparado")
                + Lead("Olá, <strong>{customerName}</strong>! Já estamos preparando o pedido <strong>{orderNumber}</strong> para envio.")
                + StatusSteps(
                    ("Pedido recebido", "done"),
                    ("Pagamento confirmado", "done"),
                    ("Em preparação", "current"),
                    ("Enviado", "pending"),
                    ("Entregue", "pending"))
                + SubHeading("Itens do pedido") + "{itemsHtml}"
                + SubHeading("Endereço de entrega") + "{addressHtml}",
            TextBody:
                "Seu pedido está sendo preparado\n\nOlá, {customerName}!\nEstamos preparando o pedido {orderNumber} para envio.\n\n[x] Pedido recebido\n[x] Pagamento confirmado\n[>] Em preparacao\n[ ] Enviado\n[ ] Entregue\n\nItens:\n{itemsText}\n\nEntrega:\n{addressText}"),

        new SeedItem(
            Key: "customer.order.shipped",
            Name: "Cliente — Pedido enviado",
            Subject: "Pedido {orderNumber} foi enviado",
            HtmlBody:
                H1("Seu pedido foi enviado")
                + Lead("Olá, <strong>{customerName}</strong>! Seu pedido já está a caminho.")
                + Card(("Pedido", "{orderNumber}"), ("Rastreio", "{trackingCode}"))
                + SubHeading("Itens do pedido") + "{itemsHtml}"
                + SubHeading("Endereço de entrega") + "{addressHtml}"
                + Button("Acompanhar entrega", "websiteUrl"),
            TextBody:
                "Seu pedido foi enviado\n\nOlá, {customerName}!\nSeu pedido ja esta a caminho.\n\nPedido: {orderNumber}\nCodigo de rastreio: {trackingCode}\n\nItens:\n{itemsText}\n\nEntrega:\n{addressText}"),

        new SeedItem(
            Key: "customer.order.invoice_pending",
            Name: "Cliente — Nota fiscal em emissão",
            Subject: "Sua nota fiscal está sendo emitida — pedido {orderNumber}",
            HtmlBody:
                H1("Sua nota fiscal está sendo emitida")
                + Lead("Olá, <strong>{customerName}</strong>! Seu pedido <strong>{orderNumber}</strong> entrou na etapa de emissão da nota fiscal. Avisaremos assim que ela estiver pronta.")
                + StatusSteps(
                    ("Pagamento confirmado", "done"),
                    ("Em preparação", "done"),
                    ("Emissão da nota fiscal", "current"),
                    ("Enviado", "pending"),
                    ("Entregue", "pending")),
            TextBody:
                "Sua nota fiscal está sendo emitida\n\nOlá, {customerName}!\nSeu pedido {orderNumber} entrou na etapa de emissão da nota fiscal."),

        new SeedItem(
            Key: "customer.order.invoice_issued",
            Name: "Cliente — Nota fiscal emitida",
            Subject: "Sua nota fiscal foi emitida — pedido {orderNumber}",
            HtmlBody:
                H1("Sua nota fiscal foi emitida")
                + Lead("Olá, <strong>{customerName}</strong>! A nota fiscal do seu pedido <strong>{orderNumber}</strong> foi emitida.")
                + Card(("Número", "{invoiceNumber}"), ("Chave", "{invoiceKey}"))
                + ButtonHref("Baixar nota fiscal", "{{invoiceDownloadUrl}}", "invoiceDownloadUrl")
                + SubHeading("Resumo do pedido") + "{itemsHtml}"
                + TotalsCard(),
            TextBody:
                "Sua nota fiscal foi emitida\n\nOlá, {customerName}!\nNota fiscal do pedido {orderNumber}.\nNúmero: {invoiceNumber}\nChave: {invoiceKey}\n\nResumo:\n{itemsText}\nTotal: R$ {total}"),

        new SeedItem(
            Key: "customer.order.invoice_cancelled",
            Name: "Cliente — Nota fiscal cancelada",
            Subject: "Sua nota fiscal foi cancelada — pedido {orderNumber}",
            HtmlBody:
                H1("Nota fiscal cancelada")
                + Lead("Olá, <strong>{customerName}</strong>, a nota fiscal do seu pedido <strong>{orderNumber}</strong> foi cancelada.")
                + Card(("Pedido", "{orderNumber}"), ("Nota fiscal", "{invoiceNumber}"))
                + Para("Se uma nova nota for emitida, você receberá um novo aviso. Em caso de dúvida, fale com nosso suporte."),
            TextBody:
                "Nota fiscal cancelada\n\nOlá, {customerName}!\nA nota fiscal {invoiceNumber} do pedido {orderNumber} foi cancelada."),

        new SeedItem(
            Key: "customer.order.delivered",
            Name: "Cliente — Pedido entregue",
            Subject: "Pedido {orderNumber} entregue",
            HtmlBody:
                H1("Pedido entregue")
                + Lead("Olá, <strong>{customerName}</strong>! Seu pedido <strong>{orderNumber}</strong> foi entregue. Esperamos que aproveite — obrigado pela preferência!")
                + Card(("Pedido", "{orderNumber}"), ("Itens", "{itemCount}"), ("Total", "R$ {total}"))
                + SubHeading("Resumo da compra") + "{itemsHtml}"
                + Button("Avaliar compra", "websiteUrl"),
            TextBody:
                "Pedido entregue\n\nOlá, {customerName}!\nSeu pedido {orderNumber} foi entregue. Obrigado pela preferencia!\n\nResumo da compra:\n{itemsText}\nTotal: R$ {total}"),

        new SeedItem(
            Key: "customer.order.refunded",
            Name: "Cliente — Pedido reembolsado",
            Subject: "Reembolso do pedido {orderNumber}",
            HtmlBody:
                H1("Reembolso realizado")
                + Lead("Olá, <strong>{customerName}</strong>! O reembolso do seu pedido foi processado.")
                + Card(("Pedido", "{orderNumber}"), ("Valor reembolsado", "R$ {total}"))
                + Para("O prazo para o valor aparecer na fatura depende da operadora do cartão (em geral, de 1 a 2 faturas)."),
            TextBody:
                "Reembolso realizado\n\nOlá, {customerName}!\nO reembolso do pedido {orderNumber} foi processado.\nValor reembolsado: R$ {total}\n\nO prazo depende da operadora do cartao."),

        new SeedItem(
            Key: "customer.order.cancelled",
            Name: "Cliente — Pedido cancelado",
            Subject: "Pedido {orderNumber} cancelado",
            HtmlBody:
                H1("Pedido cancelado")
                + Lead("Olá, <strong>{customerName}</strong>, seu pedido <strong>{orderNumber}</strong> foi cancelado.")
                + WarnNotice("<strong>Motivo:</strong> {reason}")
                + SubHeading("Itens do pedido") + "{itemsHtml}"
                + Para("Se houver cobrança, o estorno é feito automaticamente. Em caso de dúvida, fale com nosso suporte."),
            TextBody:
                "Pedido cancelado\n\nOlá, {customerName}!\nSeu pedido {orderNumber} foi cancelado.\nMotivo: {reason}\n\nItens:\n{itemsText}"),

        new SeedItem(
            Key: "customer.refund.requested",
            Name: "Cliente — Solicitação de reembolso recebida",
            Subject: "Recebemos sua solicitação de reembolso — pedido {orderNumber}",
            HtmlBody:
                H1("Solicitação recebida")
                + Lead("Olá, <strong>{customerName}</strong>! Recebemos sua solicitação de reembolso para o pedido <strong>{orderNumber}</strong> e vamos avaliá-la em breve.")
                + Card(("Pedido", "{orderNumber}")),
            TextBody:
                "Solicitação recebida\n\nOlá, {customerName}!\nRecebemos sua solicitacao de reembolso para o pedido {orderNumber}."),

        // ---- Cliente — recuperação de carrinho abandonado ----------------
        new SeedItem(
            Key: "customer.cart.abandoned",
            Name: "Cliente — Carrinho abandonado",
            Subject: "Você esqueceu alguns produtos no carrinho",
            HtmlBody:
                // Pré-header (oculto) — aparece na prévia da caixa de entrada.
                "<span style=\"display:none; max-height:0; overflow:hidden; opacity:0;\">"
                + "Seu carrinho ainda está salvo. Continue sua compra quando quiser.</span>"
                + H1("Seu carrinho está esperando por você")
                + Lead("Olá, <strong>{customerName}</strong>! Notamos que você deixou alguns produtos no carrinho. "
                    + "Se ainda quiser continuar, é só clicar no botão abaixo — guardamos tudo para você.")
                + SubHeading("Itens no seu carrinho") + "{itemsHtml}"
                // Link de recuperação: {{websiteUrl}} (marca) + token (dado). Com
                // WebsiteUrl configurado vira URL absoluta; sem ela, sobra a URL
                // relativa /cart/recover?token=… (configure Branding:WebsiteUrl
                // para o link funcionar em clientes de e-mail).
                + ButtonHrefAlways("Continuar minha compra", "{{websiteUrl}}/cart/recover?token={recoveryToken}")
                + Para("O link é pessoal e válido por tempo limitado. Se você já finalizou a compra, pode ignorar este e-mail."),
            TextBody:
                "Seu carrinho está esperando por você\n\nOlá, {customerName}!\n"
                + "Notamos que você deixou alguns produtos no carrinho:\n\n{itemsText}\n\n"
                + "Subtotal aproximado: R$ {subtotal}\n\n"
                + "Continue sua compra: {{websiteUrl}}/cart/recover?token={recoveryToken}\n\n"
                + "O link é pessoal e válido por tempo limitado. Se você já finalizou a compra, ignore este e-mail."),

        // ---- Admin -------------------------------------------------------
        new SeedItem(
            Key: "admin.sale.created",
            Name: "Admin — Nova venda",
            Subject: "Nova venda — pedido {orderNumber}",
            HtmlBody:
                H1("Nova venda registrada")
                + Lead("Um novo pedido acaba de entrar.")
                + Card(("Pedido", "{orderNumber}"), ("Data", "{date}"), ("Cliente", "{customerName}"), ("Itens", "{itemCount}"), ("Total", "R$ {total}"))
                + SubHeading("Itens vendidos") + "{itemsHtml}",
            TextBody:
                "Nova venda registrada\n\nPedido: {orderNumber}\nData: {date}\nCliente: {customerName}\nItens ({itemCount}):\n{itemsText}\nTotal: R$ {total}"),

        new SeedItem(
            Key: "admin.order.cancelled",
            Name: "Admin — Pedido cancelado",
            Subject: "Pedido {orderNumber} cancelado",
            HtmlBody:
                H1("Pedido cancelado")
                + WarnNotice("Um pedido foi cancelado.")
                + Card(("Pedido", "{orderNumber}"), ("Cliente", "{customerName}"), ("Motivo", "{reason}")),
            TextBody:
                "Pedido cancelado\n\nPedido: {orderNumber}\nCliente: {customerName}\nMotivo: {reason}"),

        new SeedItem(
            Key: "admin.order.refunded",
            Name: "Admin — Pedido reembolsado",
            Subject: "Pedido {orderNumber} reembolsado",
            HtmlBody:
                H1("Pedido reembolsado")
                + WarnNotice("Um reembolso foi processado.")
                + Card(("Pedido", "{orderNumber}"), ("Cliente", "{customerName}"), ("Total", "R$ {total}"), ("Motivo", "{reason}")),
            TextBody:
                "Pedido reembolsado\n\nPedido: {orderNumber}\nCliente: {customerName}\nTotal: R$ {total}\nMotivo: {reason}"),

        new SeedItem(
            Key: "admin.refund.completed",
            Name: "Admin — Reembolso concluído",
            Subject: "Reembolso concluído — pedido {orderNumber}",
            HtmlBody:
                H1("Reembolso concluído")
                + Card(("Pedido", "{orderNumber}"), ("Cliente", "{customerName}"), ("Itens ao estoque", "{restocked}"), ("Motivo", "{reason}")),
            TextBody:
                "Reembolso concluido\n\nPedido: {orderNumber}\nCliente: {customerName}\nItens devolvidos ao estoque: {restocked}\nMotivo: {reason}"),

        new SeedItem(
            Key: "admin.refund.requested",
            Name: "Admin — Solicitação de reembolso",
            Subject: "Cliente solicitou reembolso — pedido {orderNumber}",
            HtmlBody:
                H1("Solicitação de reembolso")
                + WarnNotice("Um cliente solicitou reembolso.")
                + Card(("Pedido", "{orderNumber}"), ("Cliente", "{customerName}"), ("Motivo", "{reason}")),
            TextBody:
                "Solicitacao de reembolso\n\nCliente {customerName} solicitou reembolso do pedido {orderNumber}.\nMotivo: {reason}"),

        new SeedItem(
            Key: "admin.low_stock_daily",
            Name: "Admin — Estoque baixo (diário)",
            Subject: "Relatório diário de estoque baixo",
            HtmlBody:
                H1("Estoque baixo")
                + Lead("Produtos com estoque igual ou abaixo do limite (<strong>{threshold}</strong>):")
                + "{itemsHtml}",
            TextBody:
                "Estoque baixo (limite {threshold})\n\n{itemsText}"),

        new SeedItem(
            Key: "admin.commercial_summary_daily",
            Name: "Admin — Resumo comercial (diário)",
            Subject: "Resumo comercial — {date}",
            HtmlBody:
                H1("Resumo comercial")
                + Lead("Desempenho do dia <strong>{date}</strong>.")
                + "{bodyHtml}",
            TextBody:
                "Resumo comercial — {date}\n\n{bodyText}"),

        // ---- Conta --------------------------------------------------------
        new SeedItem(
            Key: "customer.account.email_confirmation",
            Name: "Cliente — Código de confirmação de e-mail",
            Subject: "Confirme seu e-mail",
            HtmlBody:
                H1("Confirme seu e-mail")
                + Lead("Olá, <strong>{customerName}</strong>! Para concluir seu cadastro, utilize o código abaixo ou clique no botão para acessar a tela de confirmação.")
                + CodeBox("{code}")
                // Botão centralizado logo abaixo do código. Com WebsiteUrl vira URL
                // absoluta; sem ela, o slot {{websiteUrl}} resolve vazio e sobra a
                // URL relativa (configure Branding:WebsiteUrl para o link funcionar
                // em clientes de e-mail, que não resolvem URLs relativas).
                + ButtonHrefAlways("Confirmar meu e-mail", "{{websiteUrl}}/verify-email?email={customerEmail}")
                + Para("O código é válido por <strong>30 minutos</strong>.")
                + SecurityNotice("Se você não criou esta conta, ignore este e-mail."),
            TextBody:
                "Confirme seu e-mail\n\nOlá, {customerName}!\nPara concluir seu cadastro, utilize o código abaixo ou acesse a tela de confirmação.\n\nCódigo de confirmação: {code}\n\nO código expira em 30 minutos.\nSe você não criou esta conta, ignore este e-mail."),

        new SeedItem(
            Key: "customer.account.password_reset",
            Name: "Cliente — Código de recuperação de senha",
            Subject: "Redefinição de senha",
            HtmlBody:
                H1("Redefinição de senha")
                + Lead("Olá, <strong>{customerName}</strong>! Recebemos um pedido para redefinir sua senha. Use o código abaixo:")
                + CodeBox("{code}")
                + Para("O código é válido por <strong>30 minutos</strong>.")
                + SecurityNotice("Se você não solicitou esta alteração, ignore este e-mail — sua senha permanece a mesma."),
            TextBody:
                "Redefinição de senha\n\nOlá, {customerName}!\nSeu código é: {code}\n\nO código expira em 30 minutos.\nSe você não solicitou, ignore este e-mail."),
    };

    /// <summary>
    /// Corpos HTML <b>default antigos</b> (texto puro/HTML pobre), por chave.
    /// Usados pelo seed para um <b>upgrade idempotente e seguro</b>: só
    /// substituímos um template cujo HtmlBody atual ainda bate exatamente com
    /// o default legado — preservando qualquer edição feita pelo operador.
    /// </summary>
    public static IReadOnlyDictionary<string, string> LegacyHtmlBodies { get; } =
        new Dictionary<string, string>
        {
            ["customer.order.created"] = "<p>Olá, {customerName}!</p><p>Recebemos o seu pedido <strong>{orderNumber}</strong>.</p><p>Total: {total}</p>",
            ["customer.order.payment_confirmed"] = "<p>Olá, {customerName}!</p><p>O pagamento do seu pedido <strong>{orderNumber}</strong> foi confirmado.</p>",
            ["customer.order.preparing"] = "<p>Olá, {customerName}!</p><p>Seu pedido <strong>{orderNumber}</strong> está sendo preparado para envio.</p>",
            ["customer.order.shipped"] = "<p>Olá, {customerName}!</p><p>Seu pedido foi enviado para entrega.</p><p><strong>Código de rastreio:</strong> {trackingCode}</p>",
            ["customer.order.delivered"] = "<p>Olá, {customerName}!</p><p>Seu pedido <strong>{orderNumber}</strong> foi entregue. Obrigado pela compra!</p>",
            ["customer.order.refunded"] = "<p>Olá, {customerName}!</p><p>O reembolso do pedido <strong>{orderNumber}</strong> foi processado.</p><p>Motivo: {reason}</p>",
            ["customer.order.cancelled"] = "<p>Olá, {customerName}!</p><p>Seu pedido <strong>{orderNumber}</strong> foi cancelado.</p><p>Motivo: {reason}</p>",
            ["customer.refund.requested"] = "<p>Olá, {customerName}!</p><p>Recebemos sua solicitação de reembolso para o pedido <strong>{orderNumber}</strong>. Vamos avaliar em breve.</p>",
            ["admin.order.cancelled"] = "<p>Pedido cancelado.</p><ul><li>Pedido: <strong>{orderNumber}</strong></li><li>Cliente: {customerName}</li><li>Motivo: {reason}</li></ul>",
            ["admin.order.refunded"] = "<p>Pedido reembolsado.</p><ul><li>Pedido: <strong>{orderNumber}</strong></li><li>Cliente: {customerName}</li><li>Total: {total}</li><li>Motivo: {reason}</li></ul>",
            ["admin.sale.created"] = "<p>Nova venda registrada.</p><ul><li>Pedido: <strong>{orderNumber}</strong></li><li>Cliente: {customerName}</li><li>Total: {total}</li></ul>",
            ["admin.refund.completed"] = "<p>Reembolso processado.</p><ul><li>Pedido: <strong>{orderNumber}</strong></li><li>Cliente: {customerName}</li><li>Itens devolvidos ao estoque: {restocked}</li><li>Motivo: {reason}</li></ul>",
            ["admin.refund.requested"] = "<p>Cliente {customerName} solicitou reembolso do pedido <strong>{orderNumber}</strong>.</p><p>Motivo: {reason}</p>",
            ["admin.low_stock_daily"] = "<p>Produtos com estoque abaixo do limite ({threshold}):</p>{itemsHtml}",
            ["admin.commercial_summary_daily"] = "<p><strong>Resumo comercial do dia</strong></p>{bodyHtml}",
            ["customer.account.email_confirmation"] =
                "<p>Olá, {customerName}!</p>" +
                "<p>Seu código de confirmação é:</p>" +
                "<p style=\"font-size:24px;font-weight:bold;letter-spacing:4px\">{code}</p>" +
                "<p>O código expira em 30 minutos. Se você não criou esta conta, ignore este e-mail.</p>",
            ["customer.account.password_reset"] =
                "<p>Olá, {customerName}!</p>" +
                "<p>Recebemos um pedido para redefinir sua senha. Seu código é:</p>" +
                "<p style=\"font-size:24px;font-weight:bold;letter-spacing:4px\">{code}</p>" +
                "<p>O código expira em 30 minutos. Se você não solicitou, ignore este e-mail.</p>",
        };
}
