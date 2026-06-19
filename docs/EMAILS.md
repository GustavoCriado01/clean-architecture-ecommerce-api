# E-mails transacionais

Sistema de e-mail da loja: templates persistidos, envio **assíncrono** via Hangfire e
auditoria em `EmailLogs`. Provider real: **Resend**. Em desenvolvimento, o padrão é o
`FakeEmailProvider` (loga e não envia).

> Decisão arquitetural completa: ver `docs/decisions.md` (ADR-021).

## Arquitetura

```
Evento / comando (Register, ForgotPassword, Order*, jobs admin)
        │
        ▼
IEmailDispatcher.EnqueueAsync(templateKey, to, model, correlationId)
        │  cria EmailLog (Status=Pending) + commit
        ▼
Hangfire — fila "emails"
        │
        ▼   (Store.Worker)
SendEmailJob.SendEmailAsync(emailLogId)
        │  carrega EmailLog + EmailTemplate → renderiza → IEmailProvider.SendAsync
        ▼
EmailLog atualizado: Sent (+ ProviderMessageId) ou Failed (+ ErrorMessage)
```

| Abstração (Application) | Implementação (Infrastructure) | Papel |
|---|---|---|
| `IEmailDispatcher` | `HangfireEmailDispatcher` | Cria `EmailLog` Pending e enfileira. Único ponto usado pelo resto da app. |
| `IEmailProvider` | `FakeEmailProvider` \| `ResendEmailProvider` | Envia a mensagem já renderizada. |
| `IEmailTemplateRenderer` | `EmailTemplateRenderer` | Substitui `{placeholders}` (assunto/texto). |
| `IHtmlEmailComposer` | `HtmlEmailComposer` | Renderiza o conteúdo (com escaping) e envolve no **layout mestre white-label**. |
| `IEmailLogRepository` | `EmailLogRepository` | Persistência da auditoria. |

### Renderização HTML (layout mestre + white-label)

O HTML final é montado em duas etapas pelo `HtmlEmailComposer`:

1. **Conteúdo** — o `HtmlBody` do template (no banco) é apenas o *fragmento* do
   miolo. Placeholders `{chave}` são **HTML-escapados** (anti-XSS); chaves
   terminadas em `Html` (ex.: `{itemsHtml}`, `{bodyHtml}`) são injetadas raw
   (HTML controlado pela própria app — tabelas de relatório).
2. **Layout** — o fragmento é envolvido no `EmailLayout` (header com logo/nome,
   card branco 600px, rodapé com suporte/aviso), responsivo e compatível com
   Gmail, Outlook, Apple Mail e mobile. Tabelas + CSS inline; **sem imagens
   externas** (a única imagem possível é a logo dinâmica opcional).

Sintaxe suportada no layout/conteúdo:

| Sintaxe | Significado |
|---|---|
| `{chave}` | Placeholder de dados — **escapado**. Desconhecido vira vazio (não vaza `{...}`). |
| `{chaveHtml}` | Placeholder com HTML controlado pela app — injetado raw. |
| `{{slot}}` | Slot de marca/estrutura (whitelist) — raw já saneado. |
| `{{#if chave}}…{{/if}}` | Bloco exibido se a chave existir e não for vazia. |
| `{{#unless chave}}…{{/unless}}` | Bloco exibido se a chave **não** existir/for vazia. |

A API registra **apenas o cliente** Hangfire (enfileira); o **Store.Worker** roda o servidor
Hangfire e processa as filas `emails` (prioritária) e `default`.

## Configuração (seção `Email`)

| Chave | Env var | Default | Obrigatório |
|---|---|---|---|
| `Email:Provider` | `Email__Provider` | `Fake` | sim (`Fake` \| `Resend`) |
| `Email:FromName` | `Email__FromName` | `Store` | se `Resend` |
| `Email:FromEmail` | `Email__FromEmail` | `noreply@store.local` | se `Resend` |
| `Email:AdminAddress` | `Email__AdminAddress` | `null` | não (notificações de admin) |
| `Email:Resend:ApiKey` | `Email__Resend__ApiKey` | `null` | **se `Resend`** |
| `Email:Resend:BaseUrl` | `Email__Resend__BaseUrl` | `https://api.resend.com` | se `Resend` |

> **Validação no startup:** com `Provider=Resend`, faltando `ApiKey`/`FromEmail`/`FromName`
> a aplicação **não sobe** (`OptionsValidationException`).

## Marca dos e-mails — white-label (seção `Branding`)

Os templates **não assumem nenhuma marca fixa**. A identidade visual é resolvida
no envio com a seguinte **precedência** (campo a campo):

```
Configuração no banco (admin)  >  seção Branding (env/appsettings)  >  defaults neutros
```

- **Admin (runtime):** tela *Identidade da loja* no admin-panel → `GET/PUT /api/store-settings`
  (somente Admin). Persiste em `StoreSettings` (linha única). Editável sem deploy.
- **Ambiente:** seção `Branding` abaixo — útil para default por implantação.
- **Defaults neutros:** aplicados quando nada foi configurado.

O Worker lê a marca efetiva via `IStoreBrandingProvider` (DB sobreposto aos
defaults de ambiente). Todos os campos são opcionais.

| Chave | Env var | Default |
|---|---|---|
| `Branding:StoreName` | `Branding__StoreName` | `Sua Loja` |
| `Branding:LogoUrl` | `Branding__LogoUrl` | *(sem logo — mostra o nome)* |
| `Branding:PrimaryColor` | `Branding__PrimaryColor` | `#2563eb` |
| `Branding:SecondaryColor` | `Branding__SecondaryColor` | `#0f172a` |
| `Branding:SupportEmail` | `Branding__SupportEmail` | *(oculta o bloco)* |
| `Branding:SupportPhone` | `Branding__SupportPhone` | *(oculta o bloco)* |
| `Branding:WebsiteUrl` | `Branding__WebsiteUrl` | *(oculta links/CTAs)* |

Saneamento automático: cores são aceitas só em hex (`#rgb`/`#rrggbb`, senão
default); `WebsiteUrl`/`LogoUrl` só aceitam `http(s)`; textos de marca são
HTML-escapados antes de entrar no layout.

### Como customizar a marca de um cliente

A forma recomendada é a tela **Identidade da loja** no admin-panel (sem deploy):
preencher nome, logo (opcional), cores, suporte e site, e salvar. Os e-mails
passam a usar a nova marca imediatamente.

Para default por ambiente (ou automação), use a seção `Branding` (sem mexer em
código). Exemplo:

```bash
Branding__StoreName="Café & Cia"
Branding__PrimaryColor="#16a34a"
Branding__SecondaryColor="#052e16"
Branding__LogoUrl="https://cdn.cliente.com/logo.png"   # opcional
Branding__SupportEmail="ajuda@cafeecia.com.br"
Branding__SupportPhone="(11) 99999-0000"
Branding__WebsiteUrl="https://cafeecia.com.br"
```

A logo é **opcional**: sem `LogoUrl`, o header mostra o nome da loja em texto. O
CTA e os links do rodapé aparecem só quando há URL (`{{#if}}`). Operadores também
podem editar o HTML de cada template direto na tabela `email_templates` para
ajustes finos.

### Previews

`docs/email-previews/*.html` traz a saída real de cada template (abra no
navegador). Os arquivos são (re)gerados pela suíte de testes
(`EmailPreviewGenerator`).

## Envio de teste (admin)

Para validar visual/entrega de um template com dados reais, o admin tem um
**disparo de teste** (tela *Identidade da loja* → "Enviar e-mail de teste"):
escolhe um template, busca o cliente destinatário e dispara.

| Endpoint | Papel |
|---|---|
| `GET /api/email-templates` | Lista templates ativos (chave + nome) para o seletor. |
| `POST /api/email-templates/test-send` | Body `{ templateKey, customerId }`. |

O destinatário usa **nome/e-mail reais** do cliente selecionado; os demais
placeholders (pedido, código, rastreio, relatórios) recebem **valores de
exemplo**, então qualquer template renderiza completo. O envio passa pelo
**pipeline normal** (cria `EmailLog`, enfileira no Hangfire), portanto a entrega
depende do provider configurado: em Dev (`Fake`) o e-mail é logado e o `EmailLog`
fica auditável; com `Resend`, é entregue de verdade. Template/cliente inexistente
⇒ `404`.

### 🔒 Segurança da API Key

- **NUNCA** colocar a chave em código, `appsettings` versionado, README ou markdown.
- Ler **exclusivamente** por variável de ambiente ou user-secrets.
- A chave nunca é logada; o `ResendEmailProvider` também não loga o HTML completo.

```bash
# user-secrets (dev) — API e Worker
dotnet user-secrets set "Email:Provider" "Resend" --project src/Store.Api
dotnet user-secrets set "Email:Resend:ApiKey" "<SUA_CHAVE>" --project src/Store.Api
# repetir para src/Store.Worker (é quem efetivamente envia)
```

## Testar localmente

### Provider Fake (padrão em Development)

1. `Email__Provider=Fake` (ou omitir).
2. Subir API + Worker. Disparar um cadastro (`POST /api/auth/register`).
3. O `FakeEmailProvider` loga `To/Subject/preview`; o `EmailLog` fica `Sent` com
   `ProviderMessageId` `fake-...`. Nenhum e-mail real é enviado.

### Provider Resend (envio real)

1. **Revogar** qualquer API Key exposta anteriormente.
2. Gerar uma **nova** API Key no Resend.
3. Verificar o domínio do remetente no painel do Resend (SPF/DKIM).
4. Configurar o ambiente (Worker e API) — use o domínio do cliente:
   ```bash
   Email__Provider=Resend
   Email__Resend__ApiKey=<NOVA_API_KEY>
   Email__FromEmail=noreply@sualoja.com.br
   Email__FromName=Sua Loja
   ```
5. Subir backend + worker.
6. Disparar o fluxo de cadastro.
7. Confirmar: `EmailLog.Status = Sent`, `ProviderMessageId` preenchido e e-mail recebido.

## Templates (chave → gatilho)

| Chave | Gatilho |
|---|---|
| `customer.account.email_confirmation` | Cadastro / reenvio de código |
| `customer.account.password_reset` | Esqueci minha senha |
| `customer.order.created` | Pedido criado |
| `customer.order.payment_confirmed` | Pagamento aprovado |
| `customer.order.preparing` | Em preparação |
| `customer.order.invoice_pending` | Nota fiscal em emissão (status AwaitingInvoice) |
| `customer.order.invoice_issued` | Nota fiscal emitida (número/chave/link de download) |
| `customer.order.invoice_cancelled` | Nota fiscal cancelada |
| `customer.order.shipped` | Enviado (com código de rastreio) |
| `customer.order.delivered` | Entregue |
| `customer.order.cancelled` | Cancelado (e reembolso, que é consolidado em cancelamento) |
| `customer.order.refunded` | Reembolso (template disponível para uso manual/futuro) |
| `customer.cart.abandoned` | Recuperação de carrinho abandonado (job a cada 30 min — ver `docs/abandoned-cart.md`) |
| `admin.sale.created` | Nova venda (admin) |
| `admin.order.cancelled` | Pedido cancelado (admin) |
| `admin.order.refunded` | Pedido reembolsado (admin) |
| `admin.low_stock_daily` | Job diário 06:00 (estoque baixo) |
| `admin.commercial_summary_daily` | Job diário 22:00 (resumo comercial) |

Templates são semeados de forma **idempotente** no startup (`EmailTemplateSeedHostedService`)
e podem ser editados direto na tabela `EmailTemplates` sem serem sobrescritos.

## Auditoria — tabela `EmailLogs`

`Id, TemplateKey, ToEmail, Subject, Provider, Status (Pending|Sent|Failed),
ProviderMessageId, ErrorMessage, CreatedAt, SentAt, FailedAt, RetryCount,
CorrelationId, PayloadJson`.

Retry: 5xx/rede ⇒ transitório (Hangfire reprocessa, até 5 tentativas); 4xx ⇒ `Failed`
definitivo. O dashboard do Hangfire (`/hangfire` no Worker) mostra a fila `emails`.

## Detalhe de pedido nos e-mails (HOTFIX 2026-06-02)

Os e-mails de pedido ao cliente passaram a incluir o **resumo da compra** além do
status: tabela de itens (Produto / Qtd / Preço un. / Subtotal), totais (Subtotal,
Frete, Desconto, Total), data, quantidade de itens e **endereço de entrega**.

Placeholders adicionais providos por `OrderEmailModel`:

| Placeholder | Conteúdo |
|---|---|
| `{date}` | Data do pedido (dd/MM/yyyy) |
| `{itemCount}` | Quantidade total de itens |
| `{subtotal}` `{shipping}` `{discount}` `{total}` | Valores (formato `F2`, template prefixa `R$`) |
| `{itemsHtml}` / `{itemsText}` | Tabela de itens (HTML) / lista (texto) — via `OrderEmailHtml` |
| `{addressHtml}` / `{addressText}` | Bloco do endereço de entrega — via `OrderEmailHtml` |

> Valores dinâmicos (nome de produto, endereço) são HTML-escapados em
> `OrderEmailHtml` antes de entrarem como `*Html` (raw) no template.

### Upgrade dos templates já semeados

O `EmailTemplateSeedHostedService` agora atualiza um template para a versão mais
nova do seed quando ele **não foi editado por um operador** — detectado por
`UpdatedAt == CreatedAt` (nunca alterado após a criação) **ou** por ainda bater
com o default legado. Edições manuais (que mudam `UpdatedAt`) são preservadas.

## Botão/link no e-mail de confirmação (HOTFIX 2026-06-03)

O template `customer.account.email_confirmation` passou a incluir, além do
código, um **botão "Confirmar meu e-mail"** que leva à tela de confirmação:

- URL montada como `{{websiteUrl}}/verify-email?email={customerEmail}`.
- Com **WebsiteUrl** configurado (seção `Branding`) → URL **absoluta**.
- Sem WebsiteUrl → o slot `{{websiteUrl}}` resolve vazio e sobra o **fallback
  relativo** `/verify-email?email=…` (o botão continua presente).
- O **código** continua em destaque (caixa de código), para quem prefere digitar.
- O modelo do e-mail (`RegisterCommandHandler`/`ResendConfirmationCodeCommand`)
  já envia `customerEmail`; o botão sempre renderiza (helper `ButtonHrefAlways`).

Como o template é white-label e nunca foi editado por operador
(`UpdatedAt == CreatedAt`), o seed faz o upgrade automático no próximo startup.

## Snapshots no pedido (ADR-037)

E-mails de pedido usam o **snapshot** do cliente/endereço/itens do pedido (não o cadastro
atual). Pedidos antigos preservam nome/e-mail/preço da compra mesmo após o cliente mudar.
