# Decisões técnicas (ADR-style)

Cada decisão segue um template curto: **contexto → opções → escolha → consequências**. Datas correspondem à fase em que a decisão foi tomada.

---

## ADR-001 — Clean Architecture

**Data:** Fase 1 (2026-05-08).

**Contexto.** Backend de e-commerce com escopo amplo (catálogo, carrinho, pedido, pagamento, estoque, cupom). Domínio rico e regras de negócio relevantes — não convém colocar lógica em controllers nem em "service anêmico".

**Opções.**
- Camadas anêmicas (Controller → Service → Repository).
- Vertical slices.
- **Clean Architecture (escolhida).**

**Escolha.** 4 projetos com dependências apontando para dentro:

```
Store.Api → Store.Application → Store.Domain
Store.Api → Store.Infrastructure → Store.Application
```

`Store.Domain` não referencia nada. `Store.Application` referencia só `Store.Domain` (define interfaces de repositório/serviço). `Store.Infrastructure` implementa as interfaces. `Store.Api` é o entry-point HTTP.

**Consequências.** Custo: 4 projetos para gerenciar, 1 nível extra de indireção. Ganho: trocar provider de banco/storage/payment é uma mudança em Infrastructure sem tocar em regra de negócio; testabilidade alta.

---

## ADR-002 — .NET 8 (LTS)

**Data:** Fase 1.

**Contexto.** Era preciso escolher versão do runtime/SDK.

**Opções.** .NET 6 LTS, .NET 7 (current), .NET 8 LTS, .NET 9 (preview).

**Escolha.** **.NET 8** — LTS com suporte até nov/2026, suporta Minimal Hosting + Controllers no mesmo projeto, melhor performance em request handling, `IExceptionHandler` nativo, etc.

**Consequências.** Não há blockers. Migração para .NET 9 quando ele virar LTS é trivial.

---

## ADR-003 — PostgreSQL + EF Core Code First

**Data:** Fase 1.

**Contexto.** Banco relacional, schema deve ser versionado, projeto deve rodar local em Docker e em Azure.

**Opções.**
- SQL Server + EF (familiar mas com licenciamento).
- PostgreSQL + EF Core (open source, ótimo no Azure Database for PostgreSQL).
- PostgreSQL + Dapper (mais controle, mais boilerplate).

**Escolha.** **PostgreSQL 16 + EF Core 8 + Npgsql** em modelo **Code First** com `EntityTypeConfiguration` por agregado raiz.

**Consequências.** Migrations geradas via `dotnet ef migrations add`. Tipos de coluna explícitos (`numeric(18,2)`, `varchar(N)`). Value Objects mapeados como Owned ou Converter — ver [database.md](database.md). Sem repositório genérico — cada repositório expõe métodos focados.

---

## ADR-004 — Sem MediatR

**Data:** Fase 3.

**Contexto.** Application tem commands/queries por agregado. A escolha era usar MediatR (pipeline behaviors, despacho por `IRequest<>`) ou resolver handlers direto por DI.

**Opções.**
- MediatR com pipeline (validation, logging, transação) — abstração extra, "magia" no runtime.
- DI direto: controller resolve `ICommandHandler<TCommand>` e chama `Handle`.

**Escolha.** **Sem MediatR.** Handlers e validators são registrados por reflexão em `AddApplication(IServiceCollection)`, mas a chamada do controller é explícita:

```csharp
public async Task<IActionResult> Create(
    [FromBody] CreateProductCommand command,
    [FromServices] CreateProductCommandHandler handler,
    CancellationToken ct)
{
    var id = await handler.HandleAsync(command, ct);
    return CreatedAtAction(...);
}
```

O validator FluentValidation é resolvido por DI **dentro do handler** e chamado com `_validator.ValidateAndThrowAsync(command, ct)` antes de qualquer regra de negócio.

**Consequências.**
- Cada handler tem 1 linha a mais (chamada do validator).
- Stack trace permanece limpo no debugger — sem behaviors entre Request → Handle.
- Sem dependência adicional. Pipeline cross-cutting (transação) é assumido pelo `IUnitOfWork`, que cada handler chama explicitamente.

---

## ADR-005 — Mapster (não AutoMapper)

**Data:** Fase 3.

**Contexto.** Mapeamento de Domain ↔ DTO.

**Opções.** AutoMapper (mais tradicional), Mapster (source generation, perf maior), mapeamento manual.

**Escolha.** **Mapster.** Configurações ficam em `MappingConfig` por agregado em `Store.Application`. Performance > AutoMapper sem perder ergonomia.

**Consequências.** Curva de aprendizado curta. Mapeamento testável (testes unitários verificam round-trip). Não há dependência runtime do AutoMapper.

---

## ADR-006 — FluentValidation (validator chamado no handler)

**Data:** Fase 3.

**Contexto.** Validação de input antes da regra de negócio.

**Opções.**
- DataAnnotations (atributos em DTOs).
- FluentValidation com pipeline MediatR.
- **FluentValidation chamado direto no handler (escolhida).**

**Escolha.** 1 validator por command/query (`internal sealed`), resolvido por DI no construtor do handler:

```csharp
internal sealed class CreateProductCommandHandler
{
    private readonly IValidator<CreateProductCommand> _validator;
    // ...

    public async Task<Guid> HandleAsync(CreateProductCommand cmd, CancellationToken ct)
    {
        await _validator.ValidateAndThrowAsync(cmd, ct);
        // ... regra de negócio
    }
}
```

`ValidationException` (do FluentValidation) é capturada pelo `GlobalExceptionHandler` e vira `400 ValidationProblemDetails`.

**Consequências.** Garante validação antes de qualquer side effect. Sem pipeline behavior (consistente com ADR-004). Custo: 1 linha por handler.

---

## ADR-007 — NSubstitute (não Moq)

**Data:** Fase 6.

**Contexto.** Framework de mocking para testes unitários.

**Opções.** Moq, NSubstitute, FakeItEasy.

**Escolha.** **NSubstitute** — API minimalista, sem `Setup`/`Returns` aninhado, integra naturalmente com FluentAssertions. Sem dependência licenciada e sem o ruído contínuo do Moq sobre SponsorLink.

**Consequências.** Apenas 1 framework de mocking no projeto. Estilo consistente em todos os testes de handlers.

---

## ADR-008 — Testcontainers para integração

**Data:** Fase 6.

**Contexto.** Testes de integração precisam de um Postgres real (não SQLite, não in-memory) para validar Npgsql + migrations + comportamento de FKs, índices únicos, etc.

**Opções.**
- In-memory provider do EF Core (rápido, mas mente sobre constraints/SQL real).
- SQLite (próximo de SQL real, mas não Postgres).
- Postgres local fixo (5432) — colide com docker-compose dev.
- **Testcontainers (escolhida)** — sobe `postgres:16-alpine` por sessão, porta dinâmica.

**Escolha.** `Testcontainers.PostgreSql` em `PostgresFixture` (`IAsyncLifetime`) + `IntegrationCollection` (`ICollectionFixture`) para compartilhar o container entre classes.

**Consequências.**
- 1 container por sessão (~3 s overhead inicial).
- Migrations aplicadas via `DbContext.Database.MigrateAsync()` no `InitializeAsync`.
- 66 testes de integração em ~6 s.
- **Requer Docker rodando** localmente e no CI. Documentado em [testing.md](testing.md).

---

## ADR-009 — GUIDs únicos no lugar de Respawn entre testes

**Data:** Fase 6.

**Contexto.** Testes de integração compartilham o mesmo Postgres por sessão. Sem isolamento, registros se acumulam — colidem em `Email`/`Slug`/`Sku`/`OrderNumber` únicos.

**Opções.**
- `Respawn` (TRUNCATE de tabelas entre testes — popular no mundo .NET).
- Transações revertidas no fim de cada teste (não funciona com `WebApplicationFactory`, que abre múltiplas conexões).
- Containers efêmeros por teste (caro — ~3 s por teste).
- **GUIDs únicos por teste (escolhida).**

**Escolha.** `IntegrationTestBase` expõe `UniqueSlug()`, `UniqueSku()`, `UniqueEmail()` — todos geram strings determinísticas a partir de `Guid.NewGuid()`. Cada teste cria suas próprias entidades sem colidir com vizinhos.

**Consequências.**
- Setup de teste fica explícito (cada teste cria o que precisa).
- Sem dependência de `Respawn`.
- Banco fica "sujo" no fim da sessão — irrelevante, container é descartado.
- Não dá para inspecionar facilmente o estado do banco entre testes para debug, mas o tradeoff vale.

---

## ADR-010 — Migration NÃO roda no startup em produção

**Data:** Fase 7.

**Contexto.** Em scale-out (App Service com várias instâncias, Container Apps com `replicas > 1`), rodar `DbContext.Database.Migrate()` no startup gera race condition entre os processos.

**Opções.**
- `Migrate()` no `Program.cs` — simples, mas perigoso em scale-out.
- Migration manual via `dotnet ef database update` no deploy.
- Job dedicado de migration no pipeline CI/CD.

**Escolha.** Em produção, **rodar migration manualmente ou via CI** antes do rollout da nova versão:

```bash
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api \
  --connection "Host=...;Database=store;Username=...;Password=...;SslMode=Require"
```

Em dev local e em testes de integração, o `MigrateAsync` é chamado em **1 processo** (`PostgresFixture.InitializeAsync`), sem risco de race.

**Consequências.** Operador precisa lembrar do passo de migration no deploy. Documentado em [database.md](database.md) e em [cloud-azure.md](cloud-azure.md) seção 3.

---

## ADR-011 — ForwardedHeaders opt-in

**Data:** Fase 7.

**Contexto.** Atrás de App Service / Container Apps / Front Door, a API recebe `X-Forwarded-For` / `X-Forwarded-Proto`. Sem `UseForwardedHeaders`, `HttpContext.Connection.RemoteIpAddress` reporta o IP do proxy interno e `Request.Scheme` reporta `http`. Mas ligar o middleware em dev local sem proxy pode levar clientes a injetar headers maliciosos.

**Opções.**
- Ligar sempre.
- Desligar sempre (operador acopla manualmente em prod).
- **Opt-in via config (escolhida).**

**Escolha.** Habilitar quando `ForwardedHeaders:Enabled=true` **ou** env `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. `appsettings.Production.json` deixa `true` por padrão. Em dev, fica desligado salvo se explicitamente ligado.

**Consequências.** `KnownProxies`/`KnownNetworks` ficam limpos — aceitável atrás do proxy gerenciado do App Service / Container Apps. Operador precisa garantir a env var em prod (default já vem ligado no `appsettings.Production.json`).

---

## ADR-012 — Application Insights opt-in

**Data:** Fase 7.

**Contexto.** Telemetria opcional dependendo do ambiente.

**Opções.**
- Sempre habilitado (adiciona overhead mesmo em dev).
- Sempre desabilitado (perde sinal em prod).
- **Opt-in via connection string (escolhida).**

**Escolha.** `AddApplicationInsightsTelemetry` só é chamado se `ApplicationInsights:ConnectionString` ou env `APPLICATIONINSIGHTS_CONNECTION_STRING` estiver preenchida. Em dev sem env var → zero overhead, zero tráfego outbound.

**Consequências.** Em produção, basta plugar a connection string no App Settings → telemetria de requests, dependencies, exceptions liga automaticamente. Em dev, sem custo nenhum.

---

## ADR-013 — Azure Blob Storage com provider configurável

> **Atualizada pela [ADR-023](#adr-023--cloudflare-r2-como-provider-inicial-de-object-storage-atrás-de-ifilestorageprovider):** o contrato virou `IFileStorageProvider` (key-based, com metadados), o provider de produção recomendado passou a ser **Cloudflare R2** e o upload ganhou otimização WebP + `ProductImage`. Azure Blob continua disponível.

**Data:** Fase 4 (provider switch) + Fase 7 (Azurite local + health check).

**Contexto.** Upload de imagens de produto. Em dev local, queremos algo simples (filesystem). Em prod, Azure Blob.

**Opções.**
- Só local.
- Só Azure Blob.
- **Provider configurável (escolhida).**

**Escolha.** `Storage:Provider` aceita `Local` ou `AzureBlob`. `Store.Infrastructure/DependencyInjection.cs` registra `LocalFileStorageService` ou `AzureBlobFileStorageService` conforme o valor. Para testar Azure Blob localmente sem custo, `docker compose --profile azurite up -d` sobe o Azurite. Quando `Provider=AzureBlob`, `Program.cs` registra também um health check `azure-blob`.

**Consequências.**
- 1 interface (`IFileStorageService`), 2 implementações.
- Local protege path traversal explicitamente.
- Azure Blob exige connection string + container.
- Dev pode usar Azurite (com o profile) ou ficar em Local sem nenhuma config.

---

## ADR-014 — Azure Key Vault apenas documentado

**Data:** Fase 7.

**Contexto.** Secrets em produção (`Jwt__Key`, `ConnectionStrings__DefaultConnection`, `Storage__AzureConnectionString`) devem vir do Key Vault, não de App Settings em texto claro.

**Opções.**
- Adicionar `Azure.Identity` + `Azure.Extensions.AspNetCore.Configuration.Secrets` agora.
- Documentar o passo e não adicionar pacote.

**Escolha.** **Documentar.** Snippet de 3 linhas em [cloud-azure.md](cloud-azure.md) seção 6 mostra como acoplar Key Vault no `Program.cs`. Sem deploy real, adicionar Azure.Identity agora seria **carga sem benefício** — princípio do `CLAUDE.md` ("evitar abstrações inúteis").

**Consequências.** Trocar para Key Vault quando deploy real for feito é uma mudança localizada. Hoje secrets vêm de env vars / App Settings, que é o caminho que o Key Vault preenche transparentemente quando linkado.

---

## ADR-015 — Service Bus deferido

**Data:** Fase 7.

**Contexto.** Application emite Domain Events (ex.: `PaymentApprovedDomainEvent`) mas hoje nenhum consumidor externo escuta — eles são consumidos internamente (Order vira `Paid`) e não saem do processo.

**Opções.**
- Criar abstração `IIntegrationEventPublisher` com no-op em dev e Service Bus em prod.
- **Deferir até existir consumidor real (escolhida).**

**Escolha.** Deferir. Abstração sem consumidor é overengineering. Roadmap em `docs/cloud-azure.md` seção 10 lista os eventos candidatos (PedidoCriado, PagamentoAprovado, EstoqueAlterado) que motivariam adicionar Service Bus quando houver consumidor real (notificação, integração com ERP, BI).

**Consequências.** Hoje, eventos morrem no processo. Quando houver necessidade real, adiciona-se a interface em Application, a implementação em Infrastructure e um publish explícito no handler — sem refatoração grande.

---

## ADR-016 — Redis deferido

**Data:** Fase 7.

**Contexto.** Cache distribuído / sessão.

**Opções.**
- Adicionar `Microsoft.Extensions.Caching.StackExchangeRedis` com fallback em memória.
- **Deferir (escolhida).**

**Escolha.** Deferir. Nenhum hot path identificado hoje (catálogo é leve, sem rajada de leitura). Roadmap em `docs/cloud-azure.md` seção 10 sugere os candidatos óbvios (lista de Categorias, Produto por ID, sessão de usuário) quando o sinal de latência aparecer.

**Consequências.** Hoje, sem cache. Latência é dominada por Postgres e Npgsql (suficiente). Adicionar depois é trivial e localizado.

---

## ADR-017 — Value Objects para conceitos importantes

**Data:** Fase 2.

**Contexto.** Conceitos como dinheiro, e-mail, SKU, endereço aparecem em vários agregados. Usá-los como string/decimal solto perde tipagem e dispersa validação.

**Opções.**
- Strings/decimals soltos por todo o Domain.
- **Value Objects (escolhida).**

**Escolha.** Quatro VOs principais:

| VO | Validação no construtor | Persistência |
|---|---|---|
| `Money` | `Amount` ≥ 0, `Currency` 3 chars | Owned type (`*_Amount` + `*_Currency`) |
| `Email` | regex permissivo + normalização | `varchar(256)` + Converter |
| `Sku` | sem espaços, uppercase, 1..50 chars | `varchar(50)` + Converter |
| `Address` | Street/Number/Neighborhood/City/State/ZipCode/Country obrigatórios | Owned type (colunas planas) |

VOs lançam `ArgumentException` (caso técnico) ou `DomainException` (caso de negócio) no construtor — invariantes nunca são checados duas vezes.

**Consequências.** Domínio fica explícito (`product.SetPrice(Money.Of(10, "BRL"))` em vez de `product.SetPrice(10m, "BRL")`). Persistência exige 1 configuração a mais por uso, mas é boilerplate previsível.

---

## ADR-018 — Domínio rico (não service anêmico)

**Data:** Fase 2.

**Contexto.** Regras como "carrinho recalcula total ao adicionar item", "pedido não pode mudar para Shipped sem passar por Paid", "cupom expirado não pode ser aplicado" precisam viver em algum lugar.

**Opções.**
- Service anêmico (entidades viram POCOs, regras viram `OrderService.Cancel(orderId)`).
- **Domínio rico (escolhida).**

**Escolha.** Cada agregado raiz expõe métodos com nomes de domínio (`Order.MarkAsPaid()`, `Cart.AddItem(...)`, `Product.UpdateStock(delta)`) que validam invariantes e emitem domain events. Setters públicos são proibidos.

**Consequências.**
- Application fica fino (handlers orquestram, agregados decidem).
- Controllers ficam ainda mais finos (delegam ao handler).
- Validar regra de negócio = chamar método do agregado. Sem dispersão.

---

## ADR-019 — `/coupon/preview` e `/shipping/calculate` em Carts, não Orders

**Data:** Fase 5.

**Contexto.** O plano original previa esses endpoints em `/orders/{id}`, mas em runtime o uso é: cliente vê o carrinho, pede preview de cupom/frete antes de virar pedido. O `Order` ainda não existe nesse ponto.

**Opções.**
- Forçar criar `Order` em modo "preview" antes de calcular.
- **Expor os endpoints em `/carts/{id}` (escolhida).**

**Escolha.** `POST /api/carts/{id}/coupon/preview` e `POST /api/carts/{id}/shipping/calculate` operam sobre `cartId`. A aplicação **definitiva** do cupom acontece dentro de `CreateOrderFromCartCommand` (o `Order` é criado com cupom aplicado ou sem).

**Consequências.** API alinhada com o fluxo real do front. Sem entidade Order "fantasma" antes da finalização. Documentado em `docs/api.md`.

---

## ADR-020 — Saved payment methods são aliases/tokenizados simulados para MVP seguro

**Data:** Fase 14 (planejamento — 2026-05-25).

**Contexto.** A v1 do plano da Fase 14 previa persistir o PAN (número do cartão) cifrado em coluna `EncryptedCardNumber` com AES-GCM e chave de configuração (`Encryption:CardKey`), permitindo decrypt no momento do reuso. Essa abordagem coloca o sistema dentro de PCI scope pesado (gestão de chave, rotação, KMS, atestação, auditoria, segregação de rede) sem benefício funcional real para um MVP. A revisão arquitetural revogou essa decisão antes de qualquer implementação em código.

**Decisão.** O sistema **NÃO** armazena dados sensíveis reais de cartão.

Para suportar a UX de "cartão salvo", criamos uma abstração:

- `IPaymentMethodVault` (Application) — contrato com `RegisterCardAsync` e `ChargeAsync`.
- `FakeAliasVault` (Infrastructure, MVP) — gera um `AliasToken` opaco (`tok_fake_<guid>`), detecta `Brand` por regex, extrai `Last4Digits` e **descarta o PAN imediatamente** (variável sai de escopo).

Persistimos apenas:

- `Brand`, `Last4Digits`, `CardholderName`, `ExpirationMonth`, `ExpirationYear`, `AliasToken`, `IsDefault`.

Nunca persistimos: PAN completo, número do cartão, CVV, criptografia AES-GCM, chave criptográfica, token reversível.

CVV: **sempre** solicitado novamente em nova compra (mesmo com cartão salvo), nunca persistido, nunca logado.

**Opções consideradas.**

1. Persistir PAN cifrado com AES-GCM + key em config (v1 do plano — **revogada**).
2. Persistir alias opaco emitido por vault local fake substituível por provider real (**escolhida**).
3. Integrar Stripe/Pagar.me/Mercado Pago já no MVP — descartada por escopo (acoplaria deploy à existência de conta no PSP).

**Escolha.** Opção 2. A abstração `IPaymentMethodVault` mantém a UX profissional de "cartão salvo" (lista, default, reuso com CVV) **sem entrar em PCI scope**. Trocar a implementação para `StripeVault` / `PagarMeVault` / `MercadoPagoVault` no futuro não requer mudanças no domínio, no frontend, no checkout ou na UX — apenas swap no DI.

**Consequências.**

- Migration de `SavedPaymentMethods` **não tem** colunas `EncryptedCardNumber`, `CardNumber`, `Cvv*`, `Pan*`, `Encrypted*`. Teste de integração verifica via `information_schema.columns` (guarda contra regresso arquitetural).
- DTOs HTTP nunca expõem `AliasToken`, `cardNumber` ou `cvv`. Apenas `id`, `brand`, `cardholderName`, `last4`, `expirationMonth`, `expirationYear`, `isDefault`, `createdAt`.
- Sem `Encryption:CardKey`, sem `AES`, sem `Decrypt` em lugar nenhum — não há gestão de chave.
- Logs: convenção proibida `cardNumber`/`cvv` em `_logger.LogXxx`; destructuring policy Serilog redige automaticamente. Teste unitário no `FakeAliasVault` captura `ILogger` mock e verifica ausência de PAN.
- O `AliasToken` é opaco e válido apenas dentro do vault (no MVP, dentro do próprio processo). Em produção real, é substituído pelo token emitido pelo PSP (PCI-compliant).
- UX padrão da indústria preservada (Amazon, MercadoLivre, Stripe Elements pedem CVV novamente em cada compra).

**Verificável via teste.**

- Backend integration: `PaymentMethodsEndpoints_DB_Has_AliasToken_Not_Pan`, `PaymentMethodsEndpoints_Encrypted_Column_Does_Not_Exist`, `PaymentMethodsEndpoints_Cvv_Column_Does_Not_Exist`.
- Backend unit: `FakeAliasVault_RegisterCard_Stores_No_Pan_Or_Cvv`, `FakeAliasVault_RegisterCard_Does_Not_Log_Pan`, `SavePaymentMethodCommandHandler_Never_Calls_Repository_With_Pan`.

---

## ADR-021 — Resend como provider de e-mail real; envio assíncrono via Hangfire; auditoria em EmailLogs

**Data:** Sprint de e-mail — 2026-05-29.

**Contexto.** A Fase 13 entregou templates persistidos + `IEmailSender` com duas implementações (`FakeEmailSender` logger e `SmtpEmailSender` via MailKit). O SMTP carregava um warning de vulnerabilidade moderate do MailKit e o envio era **síncrono dentro do request/transação** — uma falha de I/O bloqueava ou era silenciosamente engolida, sem rastro auditável. Não havia histórico de e-mails enviados.

**Decisão.** Resend é o provider inicial de e-mail real. O `FakeEmailProvider` permanece como padrão em Development. O envio é **assíncrono via Hangfire** e **auditado em `EmailLogs`**.

Arquitetura (todas as abstrações na Application; implementações na Infrastructure):

- `IEmailDispatcher` — ponto de entrada único do resto da app. Cria um `EmailLog` Pending e enfileira o job. Nunca bloqueia esperando o provider.
- `IEmailProvider` — backend de envio. `FakeEmailProvider` (log seguro, sucesso fake) e `ResendEmailProvider` (`POST /emails` via `HttpClientFactory`, Bearer token).
- `IEmailLogRepository` + entidade `EmailLog` (Pending → Sent/Failed, com `ProviderMessageId`, `RetryCount`, `CorrelationId`, `PayloadJson`).
- `SendEmailJob.SendEmailAsync(Guid emailLogId)` (`[Queue("emails")]`) — processado pelo Worker: carrega log + template, renderiza, chama provider, atualiza status.

Fluxo: **evento/comando → `IEmailDispatcher` cria EmailLog Pending (commit) → enfileira Hangfire → Worker renderiza+envia → atualiza EmailLog**.

**Segurança.** A `Email:Resend:ApiKey` é lida **exclusivamente** por variável de ambiente / user-secrets. Nunca é versionada, logada, nem aparece em README/markdown. `ValidateOnStart` falha o boot se `Provider=Resend` sem ApiKey/FromEmail/FromName. O `ResendEmailProvider` não loga a chave nem o HTML completo.

**Retry.** 5xx/timeout/rede → falha transitória, relançada para o Hangfire reprocessar (`AutomaticRetry`, 5 tentativas). 4xx → falha permanente, marca `Failed` sem reprocessar.

**Consequências.**

- `SmtpEmailSender` + `IEmailSender` + pacote MailKit **removidos** (elimina o warning de vulnerabilidade). Provider passa a ser `Fake | Resend`.
- A API ganha o **cliente** Hangfire (sem `AddHangfireServer`) só para enfileirar; o Worker processa as filas `emails` + `default`.
- `OrderRepository.GetByIdAsync` passou a usar `FindAsync` (encontra a entidade rastreada ainda não persistida) — corrige bug latente: o e-mail `customer.order.created` nunca era construído porque o pedido novo não estava no banco durante o dispatch.
- Templates de cancelamento/reembolso (`customer.order.cancelled`, `admin.order.cancelled`, `admin.order.refunded`) adicionados ao seed idempotente.

**Verificável via teste.**

- Unit: `FakeEmailProviderTests`, `ResendEmailProviderTests` (payload correto, **não loga ApiKey**, 4xx permanente / 5xx transitório), `HangfireEmailDispatcherTests` (cria Pending + enfileira após commit), `SendEmailJobTests` (Sent/Failed/idempotência/template ausente), `EmailOptionsValidatorTests` (Resend sem ApiKey falha).
- Integration: `EmailLogsIntegrationTests` (cadastro/forgot/order-created geram EmailLog Pending; `SendEmailJob` com provider Fake marca Sent).

---

## ADR-022 — Templates HTML profissionais white-label (layout mestre + branding por configuração)

**Data:** Sprint de templates — 2026-06-02.

**Contexto.** Os e-mails da ADR-021 usavam HTML pobre/texto puro (`<p>...</p>`, `<ul>`), sem identidade visual, sem responsividade e sem escaping (o renderer só fazia substituição de `{placeholder}`). Faltava um padrão visual e o sistema precisava ser **white-label**: nenhuma marca fixa, qualquer cliente personalizando depois.

**Decisão.** Introduzir um **layout mestre** reutilizável e um **composer** que separa conteúdo de chrome, com a marca vinda de configuração.

- `EmailLayout` (Infrastructure) — HTML "à prova de cliente": tabelas, CSS inline, 600px, header (logo opcional/nome) + card branco + rodapé (suporte/aviso). Compatível com Gmail, Outlook, Apple Mail e mobile. **Sem imagens externas** (só a logo dinâmica opcional) → funciona offline.
- `IHtmlEmailComposer` / `HtmlEmailComposer` — renderiza o fragmento de conteúdo do template e o envolve no layout. Mini-engine com: placeholders `{chave}` **HTML-escapados** (anti-XSS; chaves `*Html` ficam raw para HTML interno de relatórios), slots `{{slot}}` (whitelist de marca, raw saneado) e condicionais `{{#if}}` / `{{#unless}}`.
- `StoreBrandingOptions` (Application/Notifications, seção `Branding`) — white-label por **Options Pattern** (sem entidade/migração de schema). Campos vazios caem em defaults neutros (`Sua Loja`, `#2563eb`, `#0f172a`); cores validadas como hex, URLs só `http(s)`.

**Por que Options e não entidade no banco.** Evita overengineering (entidade + migração + CRUD admin) para o que é, hoje, configuração de ambiente. A marca é injetada no render do Worker; pode virar DB-backed no futuro sem mudar o composer.

**Por que não tocar no schema.** O `EmailTemplate` continua com `Subject/HtmlBody/TextBody`; o `HtmlBody` passou a guardar só o *fragmento*. O upgrade dos defaults é **dados, não schema**: o `EmailTemplateSeedHostedService` substitui um template **apenas se o HtmlBody atual ainda bate exatamente com o default legado** (mapa `LegacyHtmlBodies`), preservando edições do operador.

**Consequências.**

- `SendEmailJob` passa a compor o HTML via `IHtmlEmailComposer` (assunto/texto seguem no `IEmailTemplateRenderer`).
- Relatórios admin viraram HTML estruturado: `LowStockReportService` gera **tabela** (destaque vermelho p/ estoque 0, âmbar p/ baixo) e `CommercialSummaryService` gera **dashboard** de cards + tabela de produtos, com **empty state** quando não há vendas. Valores dinâmicos são escapados (injeção raw via `{*Html}`).
- Previews reais em `docs/email-previews/*.html` (gerados pela suíte).

**Verificável via teste.** `HtmlEmailComposerTests` (escaping/XSS, raw `*Html`, condicionais `if`/`unless`, slots, fallback e branding custom, sem vazar tokens, todos os templates do seed renderizam limpos), `EmailPreviewGenerator` (materializa os previews), `SendEmailJobTests` (HTML agora envolvido no layout).

**Atualização (próximo passo — marca editável pelo admin).** A marca evoluiu de
"só Options" para **persistida e editável em runtime**, mantendo a Options como
default de ambiente:

- Entidade singleton `StoreSettings` (Domain) + migração `AddStoreSettings`; valida cor hex e URL http(s).
- `IStoreBrandingProvider`/`StoreBrandingProvider` resolve a marca **efetiva** = DB sobreposto aos defaults de ambiente, campo a campo. `HtmlEmailComposer` deixou de ler `IOptions` e passou a **receber a marca por parâmetro** (composer permanece singleton/puro); o `SendEmailJob` resolve a marca no envio.
- API `GET/PUT /api/store-settings` (AdminOnly) via CQRS (`GetStoreSettingsQuery` / `UpdateStoreSettingsCommand` + validator).
- Admin-panel: tela *Identidade da loja* (form RHF+zod, preview de cor, estados loading/erro/toast).
- **Precedência:** DB (admin) > seção `Branding` (env) > defaults neutros.
- Testes: `StoreSettingsTests` (domínio), `StoreBrandingProviderTests` (overlay), `StoreSettingsEndpointsTests` (API), `StoreSettingsForm.test` (admin-panel).

---

## ADR-023 — Cloudflare R2 como provider inicial de object storage, atrás de `IFileStorageProvider`

**Data:** Fase de imagens de produto (storage profissional).

**Contexto.** O storage anterior (ADR-013) suportava `Local`/`AzureBlob` com um contrato pobre (`IFileStorageService` devolvendo só `Uri`, sem entidade de imagem). Precisávamos de: múltiplas imagens por produto, imagem principal, otimização, e um provider de produção barato/sem egress (Cloudflare R2).

**Opções.**
- Azure Blob como provider de produção (ADR-013).
- AWS S3.
- **Cloudflare R2, compatível com a API S3 (escolhida).**

**Escolha.** R2 atrás de `IFileStorageProvider` (renomeado de `IFileStorageService`, agora devolvendo `StorageKey/PublicUrl/ContentType/SizeBytes` e deletando por key). `CloudflareR2StorageProvider` herda de `S3CompatibleFileStorageProvider` (AWS SDK S3, `ForcePathStyle`, endpoint `https://{accountId}.r2.cloudflarestorage.com`). Azure Blob e Local foram refatorados para o novo contrato. Otimização WebP + thumbnail via `IImageProcessor`/`ImageSharpImageProcessor`. Nova entidade `ProductImage` (agregada por `Product`), migração `AddProductImages`, endpoints `POST/GET/PATCH main/DELETE` em `/api/products/{id}/images`.

**Consequências.**
- 1 interface, providers Local/R2/Azure; base S3 reutilizável p/ futuro `S3StorageProvider` (AWS/MinIO).
- R2: sem custo de egress, compatível S3. Credenciais só por env var; upload sempre via backend (`AdminOnly`); cliente só consome URL pública.
- Em dev, `Local` serve `/uploads` estaticamente. Detalhes em [STORAGE.md](STORAGE.md).
- ImageSharp fixado em 3.1.11 (versões < 3.1.7 têm advisory de segurança).

---

## ADR-024 — Wishlist como agregado próprio; estado de favorito derivado de uma lista de ids no front

**Data:** Fase de favoritos (wishlist).

**Contexto.** Precisávamos de favoritos estilo grandes e-commerces: toggle por produto, sem duplicar, listagem paginada de produtos favoritados, hearts em cards/detalhe e badge no header — tudo pertencente apenas ao cliente autenticado (nada local/anônimo).

**Escolha.**
- Domínio: nova entidade/agregado `CustomerWishlistItem` (`CustomerId`, `ProductId`, `CreatedAt`), índice **único** `(CustomerId, ProductId)` e índice `(CustomerId, CreatedAt)` para ordenação "mais recentes primeiro". `CreatedAt` injetado via `IDateTimeProvider` (domínio não depende de relógio).
- Aplicação: casos de uso `AddWishlistItem` (idempotente), `RemoveWishlistItem`, `ToggleWishlistItem` (`{ isFavorite }`), `ListWishlist` (paginado, `ProductSummaryDto` com `IsFavorite=true`), `ListWishlistIds`, `ExistsWishlistItem`.
- Sem N+1: `IWishlistRepository.GetFavoritedProductIdsAsync` consulta em lote os ids favoritados de uma página de produtos; `ProductSummaryDto`/`ProductDto` ganharam `IsFavorite` (default `false`) preenchido nas queries de produto quando há cliente autenticado.
- API: `GET /api/wishlist`, `GET /api/wishlist/ids`, `POST /api/wishlist/{productId}` (toggle), `DELETE /api/wishlist/{productId}`, todos `CustomerOrAdmin`.
- Front (storefront): a verdade do estado de favorito é uma **única** query TanStack (`/api/wishlist/ids`) cacheada; hearts (cards + detalhe) e badge do header leem desse set, garantindo sincronia e optimistic update + rollback triviais. Modal de login ao favoritar sem sessão; nada é salvo localmente.

**Consequências.**
- Toggle idempotente e à prova de corrida de UI; um clique repetido alterna estado.
- Admin não tem tela de wishlist (é recurso do cliente).
- O `IsFavorite` no DTO de produto fica disponível para qualquer consumidor, mas o storefront prioriza o set de ids por simplicidade/consistência.

---

## ADR-025 — Carrinho e wishlist anônimos persistentes + merge (união) no login

**Data:** Fase de persistência/sincronização carrinho+wishlist.

**Contexto.** Wishlist e carrinho precisavam funcionar para o usuário **anônimo**, sobreviver a refresh/fechar navegador/reiniciar máquina, e ao **logar** unir-se aos dados já existentes na conta — sem nunca perder item e sem duplicar — com arquitetura preparada para múltiplos dispositivos (sync por login/refresh, sem websocket).

**Escolha.**
- **Persistência local (anônimo):** Zustand + `persist` versionado em localStorage — `store.cart` (já existia) e novo `store.wishlist` (`version`/`migrate`/`partialize`). Sobrevive a refresh/navegador/reboot.
- **Fonte de verdade do favorito no front:** `useFavoriteIds()` — servidor quando logado (`/api/wishlist/ids`), `wishlistStore` quando anônimo. `FavoriteButton` alterna local (anônimo, sem modal de login) ou via servidor (optimistic + rollback). Removido o `LoginRequiredDialog` (favoritar não exige mais login).
- **Merge no login (backend):** `POST /api/wishlist/merge` (união de ids) e `POST /api/carts/sync` (união de itens; qtd final = **máximo** entre local e backend — nunca soma, nunca perde, respeita estoque). Produtos inexistentes são ignorados (não quebram o login).
- **SyncManager (`features/sync`):** `syncOnLogin()` faz `mergeWishlist(localIds)` → grava ids no cache e limpa o store local; `syncCart(localLines)` → reconcilia o `CartDto` retornado no `cartStore`, enriquecendo itens vindos só do backend (outro dispositivo) via `GET /api/products/{id}`. Orquestrado por `useAuthSync()` (montado no `StoreShell`): roda ao logar, ao montar já logado (refresh) e ao trocar de conta.
- **Write-through logado:** enquanto logado, mudanças do carrinho local são espelhadas no backend (debounced) via `PUT /api/carts/items` (replace) — inclui propagar remoções; é a persistência server-side da sessão, distinta do merge de login.
- **Logout:** não apaga carrinho/wishlist locais.

**Regra de conflito.** A diretriz do produto é **sempre UNIÃO** no login ("nunca perder"). Consequência assumida: um item removido em um dispositivo pode ressurgir no outro ao logar (a união prevalece sobre a remoção entre dispositivos). Dentro da mesma sessão a remoção é honrada (write-through). Documentado como tradeoff explícito.

**Consequências.**
- Anônimo favorita/põe no carrinho; ao logar tudo se funde sem duplicar.
- Backend nunca apaga o local e vice-versa no merge (só une).
- Preparado para múltiplos dispositivos por login/refresh; sem realtime.

---

## ADR-026 — Notas fiscais (NF-e) como agregado próprio + 2 novos status de pedido

**Data:** Fase do módulo de Notas Fiscais.

**Contexto.** Precisávamos de um módulo de notas fiscais: inicialmente CRUD manual (admin), mas arquitetado para futura integração com emissores automáticos de NF-e. Com upload de PDF/XML, novos status de pedido, timeline, e-mails ao cliente e leitura pelo cliente do próprio pedido.

**Escolha.**
- **Domínio:** novo agregado `OrderInvoice` (Id, OrderId, InvoiceNumber, InvoiceKey, InvoiceFileUrl/StorageKey do PDF, InvoiceXmlUrl/StorageKey opcional, IsCancelled, CreatedAt/UpdatedAt/CancelledAt, UploadedByUserId). **1 pedido → 1 nota** via índice **único parcial** (`OrderId WHERE IsDeleted=false`). **Exclusão lógica** (`IsDeleted`). Migração `AddOrderInvoices`.
- **Status de pedido:** `OrderStatus` ganhou `AwaitingInvoice` (9) e `InvoiceIssued` (10), entre `Preparing` e `Shipped`. Transições: `Preparing → {AwaitingInvoice, Shipped, Canceled}`, `AwaitingInvoice → {InvoiceIssued, Canceled}`, `InvoiceIssued → {Shipped, Canceled}`. O admin nunca pula estados; `Preparing → Shipped` direto permanece válido (compat). Exigem pagamento aprovado (mesma invariante cross-aggregate de Paid/Preparing/Shipped).
- **Eventos/timeline/e-mail:** `OrderInvoicePendingDomainEvent`, `OrderInvoiceIssuedDomainEvent` (de transições do `Order`) e `OrderInvoiceCancelledDomainEvent` (do agregado `OrderInvoice` ao cancelar). `OrderStatusHistoryRecorder` grava AwaitingInvoice/InvoiceIssued como status e o cancelamento como entrada com reason marcador `invoice_cancelled` (status inalterado). 3 templates novos: `customer.order.invoice_pending`, `customer.order.invoice_issued` (número/chave/link de download + resumo), `customer.order.invoice_cancelled`.
- **Upload:** reusa `IFileStorageProvider` (R2); keys `order-invoices/{orderId}/{guid}.pdf|.xml`. PDF/XML armazenados separadamente. Sem processamento de imagem (raw).
- **API:** `GET/POST/PUT/DELETE /api/invoices` (AdminOnly, multipart no POST/PUT) + `GET /api/orders/{id}/invoice` (owner-or-admin; cliente só lê a própria).
- **Front:** Admin ganhou menu "Notas Fiscais" + `InvoicesPage`/`InvoiceFormPage`/`InvoiceDetailPage` e seção de NF no detalhe do pedido; modal de confirmação ao mudar status para os estados de nota. Storefront mostra a seção "Nota Fiscal" no detalhe do pedido (número/chave/baixar + badge "Nota Fiscal Cancelada") e os 2 novos status na timeline/badges.

**Consequências.**
- Base pronta para emissor automático (basta um serviço que crie/preencha `OrderInvoice` e dispare os mesmos eventos).
- Cliente nunca acessa NF de outro cliente (checagem de posse do pedido no controller).
- `InvoiceCancelled` aparece na timeline via marcador de reason (sem migração de schema do histórico).

---

## ADR-027 — InventoryReservation para controle profissional de estoque concorrente

**Data:** Fase de reserva de estoque.

**Contexto.** O estoque físico era decrementado na **criação do pedido**, o que
permitia oversell sob concorrência ("último item") e prendia estoque de pedidos não
pagos. Precisávamos separar estoque físico, reservado e disponível, com expiração e
segurança de concorrência.

**Escolha.**
- Novo agregado **`InventoryReservation`** (Active/Consumed/Released/Expired) com
  `ExpiresAt`. **Disponível = Stock − reservas ativas** (nunca persistido).
- **Criação do pedido** passa a criar reservas `Active` (não decrementa físico),
  dentro de transação com **lock pessimista `SELECT ... FOR UPDATE`** nas linhas dos
  produtos (`IUnitOfWork.ExecuteInTransactionAsync` + `IInventoryReservationRepository.LockProductsForUpdateAsync`).
  Sem disponibilidade → `InsufficientStockException` ("Produto sem estoque disponível no momento.").
- **Pagamento aprovado** consome reservas → `DecreaseStock` físico (barra negativo).
- **Recusa/cancelamento/reembolso**: libera reservas ativas; reembolso/cancelamento
  **antes do envio** devolve o físico das reservas consumidas (automático — `RestockItems` virou legado).
- **Hangfire** `InventoryReservationCleanupJob` (a cada 1 min) expira reservas vencidas.
- **DTOs de produto** expõem `stock`/`reservedStock`/`availableStock` (lote, sem N+1);
  storefront usa `availableStock`, admin mostra os três.

**Consequências.**
- Resolve o oversell do último item: só um pedido reserva; o outro recebe erro amigável; estoque nunca negativo.
- Estoque de pedidos não pagos é liberado por expiração.
- Mudança de comportamento: físico cai no **pagamento**, não na criação (testes ajustados).
- Devolução física de itens enviados (logística reversa) fica fora do escopo. Ver [INVENTORY.md](INVENTORY.md).

---

## ADR-028 — Dashboard executivo agregado no backend, num único endpoint

**Data:** Fase do dashboard executivo.

**Contexto.** O dashboard admin era um conjunto de cards montados a partir de
várias chamadas (categorias, produtos, pagamentos) e contagens parciais no front.
Precisávamos de um painel executivo (receita, ticket, top produtos/categorias/
clientes, status, pagamentos, estoque, cupons) com agregação eficiente.

**Escolha.**
- **Um endpoint** `GET /api/dashboard?from&to` (AdminOnly) retornando um único
  `DashboardDto`. Nenhuma chamada por card.
- **Agregação 100% no banco** via `IDashboardRepository` (EF `GROUP BY/SUM/COUNT`,
  `COUNT(DISTINCT)`, `SelectMany` sobre itens). Apenas o catálogo (id/stock/ativo)
  é materializado para os KPIs de estoque (conjunto pequeno).
- **Comparativo** vs. período anterior de mesmo tamanho; granularidade de receita
  diária (≤ ~92 dias) ou mensal.
- **Frontend:** filtro de período (presets + custom), KPI cards (valor + comparativo
  + tooltip + skeleton), **gráficos SVG próprios** (sem nova dependência — coerente
  com decisões anteriores de evitar libs), empty/error states, auto-refresh 60s.

**Consequências.**
- Carga previsível (uma query set por request) e nada de agregação no cliente.
- Heatmap temporal postergado (documentado em DASHBOARD.md).
- Sem lib de gráficos: menos peso/risco, ao custo de gráficos mais simples.

---

## ADR-029 — InventoryMovement é o livro-razão imutável do estoque

**Data:** Fase do histórico de movimentações de estoque.

**Contexto.** Faltava auditoria das mudanças de estoque (entradas, saídas,
reservas, cancelamentos, reembolsos, ajustes). Precisávamos de um histórico
completo, imutável, com saldos antes/depois e filtros, sem quebrar a reserva de
estoque (ADR-027).

**Escolha.**
- Nova entidade **`InventoryMovement`** (agregado imutável): snapshots de produto
  (nome/SKU), saldos `Physical/Reserved/Available` before/after, ator, e vínculos
  (order/payment/invoice/reservation). Tabela `InventoryMovements` com índices em
  ProductId, CreatedAt, MovementType, OrderId, OrderNumber, PerformedByUserId, Sku.
- **Ponto único** `IInventoryMovementService` cria todos os movimentos; os fluxos
  (CreateProduct → InitialStock; UpdateStock → ManualAdjustment com **Reason obrigatório**;
  reserva criada/consumida/liberada/expirada; cancelamento/reembolso) chamam-no.
- **Imutável:** sem update/delete; repositório só `Add` + leitura.
- Decisão de quantidade: `ReservationConsumed` é a saída física (`−qtd`); não há
  `Sale` duplicado. Reservas afetam disponível; consumo afeta físico.
- **API:** `GET /api/inventory-movements` (global, filtros) e
  `GET /api/products/{id}/inventory-movements` (por produto), AdminOnly.
- **Admin:** página "Movimentações de Estoque" + histórico no detalhe do produto +
  motivo obrigatório no ajuste manual.

**Consequências.**
- Auditoria completa do estoque; base para relatórios/Dashboard futuros.
- Pequena sobrecarga de escrita por evento (1 INSERT) e algumas leituras de
  "reservado" para snapshots — aceitável.
- Snapshots de reservado em lote do mesmo produto podem não encadear (físico sempre
  correto). Ver [INVENTORY-MOVEMENTS.md](INVENTORY-MOVEMENTS.md).

---

## ADR-030 — RBAC do Admin: `AdminUser` separado, 1 role por usuário

**Data:** Sprint RBAC (2026-06-07).

**Contexto.** O sistema será vendido a terceiros e precisa de um controle de acesso administrativo profissional. Até aqui havia uma entidade única `Customer` com `Role` string (`Customer`/`Admin`) — admin era um cliente promovido. Isso mistura a identidade de clientes da loja com a da equipe administrativa e não permite perfis (suporte, financeiro, logística).

**Opções.**
- Estender `Customer` com um enum de roles + `IsActive` (menos código, mas mantém clientes e admins na mesma tabela/identidade).
- **Aggregate `AdminUser` separado (escolhida)** — tabela `AdminUsers`, login próprio, enum `AdminRole` escalar.
- RBAC com permissões customizáveis por usuário / muitos-para-muitos (overengineering para a fase).

**Escolha.** `AdminUser` (Store.Domain/Admin) separado do `Customer`, com **exatamente uma** `AdminRole` (`Administrator`, `Support`, `Finance`, `Logistics`). Autorização por **permissões** (`Permission` + mapa `RolePermissions` na Application) aplicadas via `[RequirePermission]` (policy provider dinâmico) nos endpoints — substituindo o antigo `AdminOnly`. Login admin exclusivo em `/api/admin/auth/login`; o JWT carrega `Admin` (marcador de staff, compatível com endpoints `CustomerOrAdmin`) + a role específica (dirige as permissões). Senha de novos admins é **temporária gerada**, com troca obrigatória no 1º acesso (`MustChangePassword`).

**Por quê.**
- **Separar admins de clientes**: fronteira de identidade real; a tela pública da loja nunca cria/loga admins.
- **RBAC básico (1 role)**: cobre os perfis de operação sem a complexidade de N:N/ABAC; a arquitetura (enum → tabela de junção no futuro) não bloqueia evolução.
- **Autorização no backend**: o frontend só esconde menu/rotas/botões; toda ação protegida é validada no servidor (policies + checks de ownership permission-aware).
- **Admins só nascem no Admin**: criação restrita a `Administrator` (`ManageAdminUsers`); seed inicial via configuração.
- **Preparado para venda**: o comprador recebe um controle de acesso compreensível, seguro e extensível, sem amarras de manutenção.

**Consequências.** Nova tabela + migration `AddAdminUsers`; o seed migrou de `Customers` para `AdminUsers`. `Customer.Role`/`PromoteToAdmin` ficam ociosos (removíveis num ADR futuro). Regras de segurança: não é possível desativar/rebaixar o último `Administrator` ativo; usuário inativo não loga; nenhum endpoint retorna hash. Fora de escopo desta fase (mas não bloqueado): múltiplas roles, permissões por usuário, MFA, SSO, auditoria de login.

---

## ADR-031 — Trilha de auditoria administrativa (`AdminAuditLog`) + role `Auditor`

**Data:** Sprint Auditoria (2026-06-08).

**Contexto.** Produto comercial precisa de uma trilha confiável de **ações administrativas** (quem alterou preço, cancelou pedido, reembolsou, trocou role, etc.) para operação real, suporte e venda do código. Já existe o `InventoryMovement` (livro-razão de estoque), mas ele registra **movimentações físicas**, não a intenção/ação de negócio do admin.

**Opções.**
- Interceptor genérico de EF Core (captura automática). Rejeitado como solução principal: gera ruído técnico, descrições pobres e risco de vazar campos sensíveis.
- **Registro explícito nos use cases via `IAdminAuditLogger` (escolhida).**
- Reaproveitar `InventoryMovement`. Rejeitado: mistura conceitos distintos.

**Escolha.**
- Novo aggregate **`AdminAuditLog`** (tabela `AdminAuditLogs`), **imutável** (sem update/delete; repositório só `Add` + leitura). Enums `AdminAuditAction` e `AuditedEntityType`. Snapshots do ator (nome/email/role) e do recurso (display name) para sobreviver a mudanças posteriores. Campos JSON (`jsonb`) para before/after/metadata.
- **`IAdminAuditLogger`** (Application) registra explicitamente nos handlers relevantes; **apenas encena** o log (Add) e o handler comita no mesmo `SaveChanges` → **consistência transacional** (se a ação falhar, o log não persiste). É **no-op para não-admin** (cliente/sistema), tornando seguro instrumentar handlers dual-use.
- **`IAdminAuditContext`** (implementado na API sobre `IHttpContextAccessor`) fornece ator + IP/UserAgent/CorrelationId; o JWT admin ganhou a claim `name` para o snapshot.
- **Sanitizador** redige chaves sensíveis (pass/hash/token/secret/cvv/pan/…) antes de serializar — defesa em profundidade; nunca persistimos senha/hash/cartão.
- Nova role **`Auditor`** com **apenas** `Permission.ViewAuditLog`. Endpoints `GET /api/admin/audit-logs[/{id}]` exigem essa permissão.
- **Segregação de funções:** `Administrator` passa a ser "todas as permissões **exceto** `ViewAuditLog`". Nem o super-admin vê a trilha por padrão — só o `Auditor`.

**Por quê.**
- **Separado do `InventoryMovement`**: conceitos distintos (ação administrativa × movimentação de estoque); podem se relacionar, mas não compartilham tabela/entidade.
- **Imutável**: trilha de auditoria confiável exige append-only; correção gera novo evento.
- **Registro explícito**: descrição de negócio rica e controle do que entra (sem ruído nem vazamento), alinhado ao `IInventoryMovementService` já existente.
- **`Auditor` separado e só-leitura**: princípio do menor privilégio + segregação de funções — quem audita não opera, e quem opera (inclusive Administrator) não acessa a trilha por padrão. Postura profissional/vendável e compatível com compliance.
- **Backend é a fonte real**: o frontend só esconde menu/rota; toda consulta é autorizada por permissão no servidor.

**Consequências.** Nova tabela + migration `AddAdminAuditLogs` (índices em CreatedAt/AdminUserId/Action/EntityType). Handlers de produto/categoria/pedido/pagamento/cupom/usuário-admin/identidade ganham 1 dependência. O invariante "Administrator = todas" virou "todas exceto ViewAuditLog" (teste atualizado). Landing inteligente no Admin leva o Auditor direto à tela de Auditoria (ele não tem Dashboard). Fora de escopo (não bloqueado): exportação, assinatura/WORM, SIEM, auditoria de login/leitura, retenção automática, alertas.

---

## ADR-032 — Recuperação de carrinho abandonado: entidade própria + Worker/Hangfire + token seguro

**Data:** Sprint Carrinho Abandonado (2026-06-08).

**Contexto.** Recuperação de carrinho abandonado é uma das alavancas de ROI mais altas de um e-commerce: lembrar quem montou um carrinho e não finalizou converte vendas quase fechadas. Como o produto será vendido a terceiros, a feature precisa parecer comercial, ser segura (LGPD), idempotente e operável por Worker.

**Contexto técnico (auditoria).** O `Cart` é **1 por cliente** (sempre com `CustomerId`); carrinho anônimo é só client-side (storefront, localStorage), sincronizado no login. No checkout o carrinho é **esvaziado** (`cart.Clear()`) — logo "carrinho com itens" já significa "ainda não virou pedido". Não havia timestamps no `Cart` nem estrutura de consentimento de marketing.

**Escolha.**
- **Entidade separada `AbandonedCartRecovery`** (tabela própria, 1 por carrinho nesta v1) em vez de campos no `Cart`: preserva histórico, não polui o agregado de compra e permite evoluir (métricas, sequências) sem tocar no checkout. Enum `AbandonedCartRecoveryStatus` (Pending→Sent→Clicked→Recovered; terminais Expired/Skipped/Failed).
- **Worker/Hangfire** recorrente (`abandoned-cart-recovery`, a cada 30 min). A **orquestração fica na Application** (`IAbandonedCartRecoveryService`, testável); o job é gatilho fino, como os demais.
- **Abandono por inatividade:** `CreatedAt`/`UpdatedAt` no `Cart` (`Touch()` em cada mutação) + índice em `UpdatedAt`. Elegível = carrinho com itens, `UpdatedAt < agora-1h`, cliente com e-mail e opt-in, sem recuperação prévia. Regra pesada em SQL (read-model `IAbandonedCartQueryService`).
- **1 e-mail por carrinho** nesta v1: índice **único** em `CartId` (barreira contra duplicidade concorrente); o read-model exclui carrinhos já com recuperação → idempotência entre execuções.
- **Token seguro com expiração (7 dias):** opaco (32 bytes, base64url), **sem PII**; persistimos só o **hash SHA-256**. Link `/cart/recover?token=…` marca `ClickedAt`; expirado → 410, inválido → 404 (mensagens amigáveis, sem vazamento).
- **Conversão:** ao criar pedido a partir do carrinho (`CreateOrderFromCartCommand` já tem o `CartId`), marca-se a recuperação ativa como `Recovered` (+`RecoveredOrderId`), na transação do checkout.
- **LGPD/privacy by design:** novo `Customer.AcceptsMarketingEmails` (default **opt-in true**, sempre reversível). O job respeita o flag; e-mails transacionais não dependem dele.
- **Config via `appsettings`** (`Jobs:AbandonedCart`: Enabled, AbandonedAfter, TokenLifetime, MaxEmailsPerCart, BatchSize). Tela no Admin = evolução futura.

**Por quê.** Worker (não request): trabalho periódico em lote, fora do caminho do usuário, resiliente. Entidade separada: histórico/métricas sem inflar o `Cart`. 1 e-mail/carrinho: evita spam e entrega o núcleo de ROI; sequência/cupom são evolução (arquitetura não bloqueia). Token hasheado+expira: retorno fácil e rastreável sem expor dados. Prioriza e-mail conhecido: nada de captura agressiva de anônimo. ROI: recupera receita quase perdida com custo marginal, aumentando o valor comercial do código.

**Consequências.** Migration `AddAbandonedCartRecovery` (`Carts.CreatedAt/UpdatedAt`+índice, `Customers.AcceptsMarketingEmails` default true, tabela `AbandonedCartRecoveries` com únicos em `CartId`/`TokenHash`). Handlers de carrinho chamam `Touch()`. Template white-label `customer.cart.abandoned`. Endpoint público `GET /api/store/cart/recover`. Rota storefront `/cart/recover`. Fora de escopo (não bloqueado): múltiplos e-mails/sequência, cupom automático, dashboard de ROI, tela admin, recuperação de anônimo sem e-mail, SMS/WhatsApp/push.

---

## ADR-033 — Hardening de segurança: rate limit, lockout admin, log de acesso, headers e CSRF/XSS

**Data:** Sprint Hardening de Segurança (2026-06-09).

**Contexto.** Produto comercial precisa de postura de segurança operável: conter brute-force/credential stuffing no login, dar rastreabilidade de acesso administrativo, fechar lacunas OWASP (headers, CORS, payloads, erros) e documentar as decisões para quem compra o código. A base já tinha RBAC, 401 genérico, IDOR, PBKDF2 e erros sem stack trace em prod; faltava rate limit, lockout, log de acesso e headers.

**Escolhas.**
- **Rate limiting** com o limiter nativo do ASP.NET Core (sem dependência nova): políticas nomeadas de **janela fixa por IP** em login (cliente e admin), reset de senha, reenvio de código e recuperação de carrinho, mais um **limite global** brando para anônimo. Rejeição padronizada em **429 `application/problem+json`** com `Retry-After` (mesmo padrão do cooldown de reenvio). Configurável (`RateLimiting`), desligável.
- **Lockout só no admin** (`AdminUser.FailedLoginAttempts`/`FirstFailedLoginAt`/`LockoutUntil`): N falhas em janela → bloqueio temporário; resposta segue **401 genérico** (não revela o lockout). Cliente fica só com rate limit — **evita DoS de bloqueio de conta** por tentativas em massa. (`AdminLockout` configurável.)
- **Anti-timing**: `IPasswordHasher.VerifyDummy` roda uma PBKDF2 de custo equivalente quando o usuário não existe, equalizando o tempo de resposta (anti-enumeração por timing).
- **Log de acesso separado** (`AdminAccessLog`, append-only): login ok/falho, conta inativa/bloqueada e **401/403 em `/api/admin/*`** (via `IAuthorizationMiddlewareResultHandler`). Mantido **distinto do `AdminAuditLog`** (ações de negócio): login falho não tem ator e gera volume. E-mail **mascarado** (`a***@dom`), motivo **genérico**. Leitura por `GET /api/admin/access-logs` reusando a permissão **`ViewAuditLog`** (RBAC simples nesta v1).
- **CSRF**: avaliado — a autenticação é **só Bearer em header, sem cookies/refresh em cookie**, então CSRF não se aplica; **não** introduzimos anti-forgery artificial (documentado). Se migrar refresh para cookie, aplicar `HttpOnly`+`Secure`+`SameSite`+anti-forgery.
- **XSS**: front sem `dangerouslySetInnerHTML` (escaping padrão do React); backend escapa HTML de e-mail/branding. Token em **localStorage** é aceitável dada a ausência de sinks de XSS (documentado); cookie httpOnly exigiria infra de refresh (fora de escopo).
- **Headers de segurança** (`SecurityHeadersMiddleware`): `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy` e uma **CSP conservadora** (`default-src 'none'`; isenta no Swagger). **HSTS** condicional (só prod). Limite **global de corpo 1 MB** (uploads elevam via `[RequestSizeLimit]`).
- **CORS**: mantido sem wildcard, origens por ambiente (documentado). **Hangfire Dashboard**: Basic-Auth mínimo + flag/doc recomendando desabilitar ou proteger por rede em prod (não forçado).

**Por quê.** Limiter nativo = zero dependência e config limpa. Lockout só admin = protege o alvo de maior valor sem expor clientes a DoS de bloqueio. Log separado = trilha de negócio enxuta/imutável + segurança com volume próprio. CSRF avaliado (não inventado) porque o modelo Bearer não é vulnerável. Headers/CSP conservadores fecham OWASP sem quebrar Swagger/assets. Tudo configurável e documentado — postura vendável.

**Consequências.** Migration `AddAdminAccessLogAndLockout` (tabela `AdminAccessLogs` + colunas de lockout em `AdminUsers`) **aplicada em dev**. Novos middlewares afetam todas as respostas (headers). Rate limit fica **desligado por padrão nos testes de integração** (muitos logins em sequência); ligado em prod/dev. Fora de escopo (não bloqueado): MFA/2FA, captcha, WAF/SIEM, criptografia de campo, rotação de refresh, CSP perfeita, política avançada de senha, lockout de cliente.

---

## ADR-034 — Resiliência operacional: pagamento atrasado não reabre pedido; `OrderOperationalIssue` + estorno automático

**Contexto.** Em operação real, o fluxo de e-commerce encontra estados inconsistentes: pagamento aprovado **depois** de o pedido ter sido cancelado/expirado, webhook duplicado/atrasado, reserva de estoque expirada antes do pagamento, transição de status inválida vinda de evento externo. O modelo anterior só cobria o caminho feliz + cancelamento. Auditoria também revelou um bug: o pagamento aprovado por **cartão** (`CreatePaymentCommand`) marcava o pedido como pago **sem consumir a reserva** nem baixar o estoque físico — apenas o `simulate-approval` consumia — causando **oversell silencioso**.

**Decisão.**
- **Decisão central de negócio:** quando um pagamento é aprovado tardiamente (pedido já cancelado/expirado, ou reserva já liberada), **NÃO reabrir o pedido automaticamente**. Em vez disso: marcar o pagamento como `LateApproved`, abrir uma **`OrderOperationalIssue`** e **tentar estorno automático** (se `Resilience:AutoRefundEnabled` e o provider suportar); se o estorno falhar/indisponível, encaminhar para **revisão manual** no Admin. Nunca consumir estoque nem criar frete nesse caminho.
- **`OrderOperationalIssue`** é um agregado novo — a fila de trabalho da operação. É **distinto** de `AdminAuditLog` (ação administrativa) e de `InventoryMovement` (movimento de estoque). Tem `IssueType`, `Status` (Open/InProgress/Resolved/Ignored/Failed), `Severity`, `RetryCount`, `LastError`, vínculos com pedido/pagamento/frete.
- **Aprovação unificada (`IPaymentApprovalService`)**: checkout com cartão, `simulate-approval` e webhook passam pela MESMA regra — consumir reserva → pagar → criar frete (caminho feliz) ou aprovação tardia (caminho de inconsistência). Isso **corrige o oversell** do cartão.
- **Máquina de estados endurecida**: novos status de pedido (`Expired`, `Failed`, `RequiresManualReview`) e de pagamento (`RefundPending`, `RefundFailed`, `LateApproved`, `RequiresManualReview`). Estorno deixa de ser "infalível": `BeginRefund → ConfirmRefund | FailRefund`. Pedido pago com **frete falho** vai para retry/revisão — **nunca** é cancelado automaticamente. Pedido **enviado** não usa cancelamento simples (já barrado pelo domínio).
- **Admin**: nova tela "Problemas Operacionais" + endpoints (`/api/admin/operational-issues`) com `View/ManageOperationalIssues` (RBAC). Resolver/ignorar/retry geram `AdminAuditLog`.
- **Worker**: jobs para expirar pedidos sem pagamento, reprocessar frete com falha, re-tentar estornos e detectar pedidos presos — idempotentes e com limite de tentativas.

**Por quê.** Reabrir pedido automaticamente gera overselling, envio indevido, problema fiscal e péssima UX. Estorno automático (quando seguro) protege o cliente sem intervenção. Issues operacionais separadas da auditoria mantêm responsabilidades limpas. Máquina de estados explícita evita corrupção de estado por eventos fora de ordem.

**Consequências.** Migration `AddOperationalResilience` (tabelas `OrderOperationalIssues`, `Shipments`, `ProcessedExternalEvents` + colunas em `Payments`) **aplicada em dev**. Fora de escopo (preparado para evoluir): reabertura manual, cancelamento/devolução parcial, logística reversa, saga/outbox completa.

---

## ADR-035 — Frete como agregado próprio (`Shipment`) com criação resiliente

**Contexto.** Existia apenas `IShippingService` (cálculo de custo). Sem entidade de remessa, os cenários "pago mas frete falhou" e "frete criado depois cancelado" não eram representáveis.

**Decisão.** Criar o agregado **`Shipment`** (1 por pedido na v1) com máquina de estados própria (`NotRequested → PendingCreation → Created → … → Delivered/Cancelled`, com `CreationFailed`/`CancelFailed`/`RequiresManualReview`). Abstração **`IShippingProvider`** (criar/cancelar) separada de `IShippingService` (custo); implementação `FakeShippingProvider` configurável para simular falhas. A criação ocorre após o pagamento; **falha NÃO cancela o pedido** — gera issue `ShipmentCreationFailedAfterPayment` e o frete fica `CreationFailed` para reprocessamento (Worker/Admin), com revisão manual ao esgotar tentativas.

**Consequências.** Tabela `Shipments`. Provider real (Correios/Melhor Envio) troca a implementação sem tocar no domínio.

---

## ADR-036 — Idempotência de eventos externos (`ProcessedExternalEvent`) + webhook atrás de flag

**Contexto.** Webhooks de pagamento podem chegar **duplicados** ou **fora de ordem**. Sem deduplicação, o mesmo evento duplicaria pedido/frete/movimento/e-mail.

**Decisão.** `ProcessedExternalEvent` com índice único `(Provider, ProviderEventId)` e um `IIdempotencyGuard` que registra o evento na MESMA transação do efeito. Eventos repetidos são **no-op idempotente**; eventos que tentariam regredir um status crítico (ex.: `payment_failed` após aprovação) não são aplicados e geram issue `PaymentWebhookOutOfOrder`. O endpoint `POST /api/payments/webhook` fica **desligado por padrão** (`Resilience:PaymentWebhookEnabled=false`) — o gateway atual é fake e a aprovação é manual; liga-se quando houver provider real (validar assinatura HMAC então).

**Consequências.** Tabela `ProcessedExternalEvents`. Pagamento ganhou `ExternalPaymentId` para reconciliação.

---

## ADR-037 — Pedido como documento histórico: snapshots no momento da compra

**Contexto.** O pedido é um documento operacional/fiscal/financeiro. Se ele referenciar o estado **atual** de entidades mutáveis (produto, preço, SKU, imagem, endereço, cliente, cupom, frete), pedidos antigos passam a "mentir" quando essas entidades mudam: produto renomeado/reprecificado, SKU alterado, cliente que troca nome/e-mail, endereço editado, cupom desativado, tabela de frete atualizada, produto removido (quebra a visualização). Auditoria: o pedido já congelava `ShippingAddress` (owned VO) e os totais (`Subtotal/ShippingCost/Discount/Total`), e o item já guardava `ProductName`+`UnitPrice`. **Faltavam** snapshots de cliente, item rico (SKU/imagem/categoria/preço original/fonte), cupom (regra) e frete (prazo); além disso os e-mails liam o `Customer` **vivo**.

**Decisão.** O pedido **congela snapshots no momento da criação** e a exibição futura usa SEMPRE o snapshot, nunca o estado atual:
- **Item (`OrderItem`)**: `ProductSku`, `ProductImageUrl`, `ProductCategoryId/Name`, `OriginalUnitPrice`, `UnitPrice` (aplicado), `PriceSource` (Regular/Promotional), `LineTotal`. `PromotionalUnitPrice` é **derivado** (não persiste) — evita owned-Money opcional dentro de coleção owned (limitação do EF Core).
- **Cliente (`CustomerSnapshot`)**: nome, e-mail, telefone, documento opcional (`Customer.Document`/`Type` — PF/PJ; LGPD: fora de endpoints públicos), congelados no pedido.
- **Endereço (`OrderAddressSnapshot`)**: VO dedicado (não reusa o `Address` genérico) com os campos do endereço + **destinatário** (nome/telefone). Migration migra as colunas `ShippingAddress_*` existentes.
- **Cupom (`CouponSnapshot`)**: código, tipo, valor, descrição e desconto aplicado — preserva a regra mesmo se o cupom mudar.
- **Frete (`ShippingSnapshot`)**: custo, prazo estimado e CEP de destino (leve; `IShippingService` agora retorna `ShippingCalculation` com ETA).
- **Pagamento (`Payment`)**: `Provider`, `Installments`, `CardBrand`, `CardLast4` — apenas dado seguro; **nunca** PAN/CVV/token.
- **E-mails**: passam a usar o snapshot do cliente/endereço/itens do pedido, não o cadastro atual.
- **Imutabilidade**: snapshots não têm endpoint de edição; cada `Money` owned é uma instância distinta (EF não compartilha owned entre navegações).

**Por quê.** Protege histórico de atendimento, fiscal e financeiro; evita exibir preço/nome atuais em pedidos antigos; mantém o pedido íntegro mesmo se o produto for removido. Snapshot ≠ versionamento completo de produto: guarda só o necessário para o histórico comercial da venda (o `InventoryMovement` continua sendo o livro-razão de estoque, com seu próprio snapshot).

**Consequências.** Migration **`AddOrderHistoricalSnapshots`** (colunas em `Orders`/`OrderItems`/`Payments`, migração das colunas de endereço, `Customers.Document/Type`) **aplicada em dev**, com **backfill** dos pedidos existentes (preços derivados; produto/cliente/cupom a partir do estado atual com fallback para removidos — limitações em `database.md`). Fora de escopo (arquitetura preparada): variantes/peso/dimensões/marca (não existem no domínio), módulo fiscal completo, loja/multi-tenant.

---

## ADR-038 — Delete lógico (soft delete) para Produto, Categoria, Cliente e Cupom

**Contexto.** Excluir fisicamente Produto, Categoria, Cliente ou Cupom destrói dados relevantes para histórico, operação, auditoria, relatórios e suporte, e arrisca quebrar integridade referencial (pedidos, movimentações de estoque, trilha de auditoria). Antes desta decisão **não havia exclusão física** desses agregados — o "remover" do Admin era apenas `Deactivate` (`IsActive=false`), conflando dois conceitos distintos: **inativar** (pausar, reversível, ainda visível como inativo) e **deletar** (remover da operação ativa, preservando o registro).

**Decisão.** Introduzir **delete lógico** próprio, **distinto de `IsActive`**, via interface `ISoftDeletable` (campos escalares `IsDeleted`, `DeletedAt`, `DeletedByAdminUserId`, `DeleteReason`) implementada por `Product`, `Category`, `Customer` e `Coupon`. Métodos de domínio `SoftDelete(adminId, reason, now)` e `Restore(adminId, now)`. **Restauração incluída** nesta entrega.
- **Sem EF Global Query Filter**: filtragem **explícita** nas queries (evita esconder indevidamente dados de pedidos antigos, auditoria, estoque, relatórios e backoffice — risco alto com filtro global e muitos joins). Queries públicas/da Store **sempre** excluem removidos; o Admin usa endpoints/escopo dedicados (`SoftDeleteScope`).
- **Guardas de domínio endurecidas**: `Product.EnsureCanBeSold` e `Coupon.CanBeUsed/EnsureCanBeUsed` bloqueiam removidos; `Activate()` lança se removido (restaurar primeiro). Login (`LoginCommand`), criação de carrinho e checkout bloqueiam cliente removido.
- **Categoria**: não pode ser removida se tiver produtos **não removidos** associados (mensagem orienta mover/remover antes).
- **Unicidade só entre não removidos**: índices únicos **parciais** (`WHERE "IsDeleted" = false`) em `Sku`, `Slug`, `Email`, `Code` → identificadores podem ser reaproveitados após remoção; **restore bloqueia (409)** se o identificador já estiver em uso por um registro ativo.
- **Pedidos antigos**: preservados via snapshots (ADR-037) — não são recalculados nem ocultados quando o produto/cupom/cliente é removido.
- **RBAC**: novas permissões `DeleteProducts/Categories/Customers/Coupons`, herdadas **somente** pelo `Administrator` (nenhum outro role as lista) → só o Administrador deleta/restaura.
- **Auditoria**: `AdminAuditLog` em todo soft delete/restore (novas ações `*SoftDeleted`/`*Restored`; novo `AuditedEntityType.Customer`).

**Por quê.** Faz o sistema parecer um produto comercial: preserva histórico/operação/auditoria, evita perda de dados e quebras de integridade, e separa com clareza "pausar" de "remover". Filtro explícito (em vez de global) protege o histórico e o backoffice.

**LGPD.** Delete lógico de cliente **não é anonimização**: bloqueia login/compras e oculta o cliente das listagens comuns, mas **preserva** dados e pedidos para fins operacionais/históricos. Anonimização completa / direito ao esquecimento ficam como **evolução futura** (ver `security.md`).

**Consequências.** Migration **`AddSoftDelete`** (4 colunas + índices parciais/compostos nas 4 tabelas) **gerada e aplicada em dev**. Endpoints novos: `DELETE` + `POST .../restore` para os 4 recursos, `GET /api/products/admin` e `GET /api/categories/admin` (filtro de status), e parâmetro `status` em `GET /api/customers` e `GET /api/coupons`. Store e Admin tratam removidos (Store oculta/404 e bloqueia carrinho/checkout/cupom; Admin filtra, mostra badge "Removido" e ações Remover/Restaurar conforme permissão). Fora de escopo: hard delete físico, anonimização LGPD, lixeira dedicada, bulk delete, workflow de aprovação, histórico completo de alterações.

---

## ADR-039 — Resiliência de integrações externas: timeout, retry, fallback, idempotência (Polly v8)

**Contexto.** Integrações externas (frete, pagamento, e-mail, storage, CEP e futuras Correios/Mercado Pago/Resend/R2) podem ficar lentas, indisponíveis, retornar 5xx/timeout, responder duplicado ou aprovar tarde. Antes desta decisão **não havia Polly nem retry/backoff/circuit breaker**; só timeouts pontuais de `HttpClient` (ViaCep configurável, Resend fixo em 15s). A resiliência operacional (ADR-034/035/036) já tratava reprocessamento via Worker, mas faltava a camada de **resiliência de chamada** padronizada.

**Decisão.** Camada padronizada com **`Microsoft.Extensions.Http.Resilience` (Polly v8)**: pipelines nomeadas por integração (`shipping-quote`, `shipment-creation`, `payment`, `refund`, `email`, `storage`, `zipcode`) construídas da config (`ExternalIntegrations`) e executadas por um `IResilienceExecutor` (Infrastructure) que emite logs estruturados (provider/operação/duração/resultado/timeout) **sem dados sensíveis**. Política: **Timeout total** (mais externo) → **Retry** (backoff exponencial + jitter, só transitórios) → **Circuit breaker** (interno, opcional). Classificação transitório×permanente via predicado único: transitórios = timeout/`HttpRequestException`/rede/`TransientIntegrationException` (lançada por providers em 5xx/408/429); permanentes (400/401/403/404/validação) **voltam como dado** e não são re-tentados.

Regras por integração:
- **Cotação de frete (checkout):** timeout **total de 3s**, ≤1 retry curto; decorator `ResilientShippingService` aplica **fallback estimado** (config `Fallback`) quando o provider falha/abre o circuito; sem fallback habilitado, propaga erro para a UI. O pedido grava `ShippingSnapshot.Source` (ProviderQuote/Estimated) + `Message`.
- **Criação de envio (pós-pagamento):** timeout + retry com backoff + circuit breaker; **sem fallback falso** — falha gera/atualiza `OrderOperationalIssue`, mantém o pedido pago e o Worker reprocessa (ADR-035). Idempotency key estável (orderId).
- **Pagamento (cobrança):** retry **só com idempotency key** (`payment:{id}`); **timeout/incerteza ≠ falha** → não aprova nem recusa: marca `RequiresReconciliation`, abre issue `PaymentReconciliationRequired` e um job (`reconcile-pending-payments`) consulta o provider depois (`GetPaymentStatusAsync`) para aprovar/recusar — **nunca recobra**. **Sem fallback financeiro**, sem circuit breaker no pagamento.
- **Estorno:** retry com idempotency key (`payment:{id}:refund`); timeout/transitório **mantém `RefundPending`** (não marca `RefundFailed`) para o Worker reconciliar; recusa definitiva → `RefundFailed`.
- **E-mail:** timeout + retry no provider; falha **não cancela pedido** (envio assíncrono via Hangfire); **dedup** por `EmailLog.DedupeKey` (ex.: `template:order`).
- **Storage:** decorator `ResilientFileStorageProvider` (timeout + retry, conteúdo bufferizado para reenvio); **não persiste URL se o upload falhar**.
- **CEP:** timeout curto + retry; **fallback para preenchimento manual** (retorna null), nunca bloqueia o checkout, sem issue.

**Por quê.** Protege a experiência (frete não trava o checkout) e a integridade financeira (sem cobrança/estorno duplo, sem aprovação falsa), com observabilidade e configuração por provider — fazendo o sistema parecer um produto comercial pronto para operação real. Polly v8 é o padrão moderno do .NET 8, evitando retry/backoff manuais.

**Consequências.** Pacote `Microsoft.Extensions.Http.Resilience` (e bump de `Microsoft.Extensions.Http` 8.0.0→8.0.1). Migration **`AddExternalResilience`** (gerada e **aplicada em dev**): `Payments.RequiresReconciliation/ReconciliationReason/ReconciliationRequestedAt` (+índice), `Orders.ShippingSnapshot_Source/_Message`, `EmailLogs.DedupeKey` (+índice). Novos: `IResilienceExecutor`, pipelines, `PaymentReconciliationRequired`, job de reconciliação, `GetPaymentStatusAsync` no gateway, modos de simulação nos fakes (`Transient`/`ReconcileStatus`/`CreationTransient`). Fora de escopo: OpenTelemetry/Prometheus, roteamento multi-provider, DLQ/outbox completos, alertas externos — a arquitetura não os bloqueia. Ver `shipping.md` e `payment.md`.

---

## ADR-040 — Idempotência de checkout/pagamento e proteção de concorrência

**Contexto.** Operações críticas podiam aplicar efeito duplicado sob duplo clique, retry de rede, requisições concorrentes, webhook duplicado, retry de Worker ou resposta tardia do provider. Diagnóstico: webhook já era idempotente (`ProcessedExternalEvent`, único `(Provider,EventId)`) e frete já era 1/pedido (único em `Shipments.OrderId`); **lacunas**: checkout (sem chave; duplo clique gerava 2 pedidos), criação de pagamento (múltiplos pagamentos ativos por pedido), consumo de reserva (a 2ª chamada criava reserva sintética e **baixava o estoque de novo**), movimentos de estoque sem dedup, e ausência de tradução de violação de unicidade do banco para resposta idempotente.

**Decisão.** Defesa em CAMADAS:
1. **Idempotência de requisição** — entidade `IdempotencyRecord` (`Scope`,`Key` único) + `IIdempotencyService` (begin→complete; a unicidade no banco arbitra corridas; payload divergente com a mesma key → **409**). Header **`Idempotency-Key`** opcional (frontend sempre envia); na ausência, fallback derivado do contexto.
   - **Checkout**: key = header ?? `checkout:{cartId}:{cart.UpdatedAt.Ticks}` (versão do carrinho evita colidir entre compras do mesmo carrinho reutilizado). Replay devolve o pedido existente — não "carrinho vazio".
   - **Criar pagamento**: key = header; **+ guarda de "pagamento ativo por pedido"** (repetir o create devolve o pagamento ativo) com **índice único parcial** `Payments(OrderId) WHERE Status NOT IN (Refused,Canceled)` como última linha.
2. **Guardas de domínio** (já existentes, reforçadas): máquina de estados de pagamento/estorno/frete; aprovação só de `Pending`; estorno não duplica (`RefundPending`/`Refunded`).
3. **Estoque**: consumo idempotente (pula se já há reserva `Consumed` para o pedido/produto) + `InventoryMovement.DedupKey` **único parcial** (`consume`/`refund`/`cancel`) — impede baixa/movimento dobrado mesmo sob concorrência.
4. **E-mail**: `EmailLog.DedupeKey` **único parcial** (dedup garantido no banco).
5. **Concorrência real**: `xmin` do PostgreSQL como **concurrency token** em `Payment`; `[DisableConcurrentExecution]` nos jobs (retry de frete/estorno, reconciliação, limpeza); `DbUpdateException` (unique 23505) → **409** no `GlobalExceptionHandler`.

`Order.CartId` é apenas rastreabilidade (**não** único — o carrinho é reutilizável). TTL do `IdempotencyRecord` = 48h (configurável), com job `cleanup-idempotency-records` que nunca remove `InProgress`.

**Por quê.** Banco como última linha de defesa (constraints) além da validação no código — corridas reais resultam em violação de unicidade, traduzida em resposta idempotente/409, em vez de efeito duplicado. `PaymentId + OrderId`/`ProviderEventId`/`Idempotency-Key` cobrem os diferentes vetores e preparam o sistema para um gateway real (ex.: Mercado Pago), onde retries e webhooks duplicados são a norma. `ProcessedExternalEvent` (eventos externos) e `IdempotencyRecord` (requisições) coexistem — retenções e ciclos de vida distintos.

**Consequências.** Migration **`AddIdempotencyAndUniqueGuards`** (gerada e **aplicada em dev**): tabela `IdempotencyRecords` (único `Scope,Key`), `Orders.CartId`, `InventoryMovements.DedupKey` (único parcial), `EmailLogs.DedupeKey` → único parcial, `UX_Payments_OrderId_Active` (único parcial), `Payment` via `xmin` (coluna de sistema — sem DDL, o `AddColumn` gerado foi removido à mão). Novos: `IdempotencyRecord`/serviço/contexto/job, `IPaymentRepository.GetActiveByOrderIdAsync`. Fora de escopo: outbox/saga/distributed-lock(Redis)/event-sourcing — arquitetura preparada. Ver `worker.md`, `payment.md`.

---

## ADR-041 — Central de Alertas Operacionais (`OperationalAlert`) no Admin

**Contexto.** O sistema já produzia sinais operacionais (pedidos travados, falhas de frete/estorno, circuito de integração aberto, `OrderOperationalIssue`, estoque baixo, falha de e-mail, jobs falhando), mas a única forma de enxergá-los era ler logs técnicos ou abrir o dashboard do Hangfire — inviável para operação. Faltava uma visão **acionável e sem ruído** do que precisa de atenção agora. Não é observabilidade avançada (Datadog/Grafana): é uma central interna, deduplicada e acionável.

**Decisão.** Entidade `OperationalAlert` (agregado próprio) com `Type` (20 tipos), `Severity` (Info/Warning/Critical), `Status` (Open/Acknowledged/Resolved/Ignored), `DedupKey`, contadores de ocorrência e referências opcionais (pedido/pagamento/frete/issue/job/provider/entidade).
1. **Dedup + reopen** — `DedupKey` com **índice único parcial** sobre alertas ativos (`Status IN (Open,Acknowledged)`). `IOperationalAlertService.RaiseAsync`: alerta ativo → incrementa ocorrência (severidade só escala para cima); senão alerta terminal recente (< **cooldown de 120 min**, configurável) → reabre; senão cria novo. Evita spam por thresholds + dedup.
2. **Detecção** — job Hangfire `detect-operational-alerts` (cron `*/15`, `[DisableConcurrentExecution]`) varre o banco (pedidos travados por status, pago-sem-frete, reconciliação/estorno presos, fretes falhos, estoque baixo/zerado, e-mails falhando) e **espelha 1:1 toda `OrderOperationalIssue` aberta** como alerta `OperationalIssueOpen` (severidade derivada da issue). `SafeRaiseAsync` faz save por item + `DiscardChanges()` no erro, então um item ruim não derruba o lote. Resolver/ignorar o alerta **não** altera a issue; se a issue vira terminal, o alerta-espelho é auto-resolvido.
3. **Fontes em tempo (quase) real** — `ResilienceExecutor` levanta `IntegrationCircuitOpen` ao abrir o circuito (best-effort via `IServiceScopeFactory`); filtro Hangfire `JobFailureAlertFilter` levanta `JobRepeatedFailure` em falha de job (sem tabela `JobExecutionLog` nesta versão).
4. **RBAC** — leitura por `ViewOperationalAlerts` (Support/Finance/Logistics; **não** Auditor — segregação); ações acknowledge/resolve/ignore por `ManageOperationalAlerts` (**somente Administrator** na v1; escopo por domínio é evolução futura). Toda ação manual registra `AdminAuditLog`.
5. **UI** — Central de Alertas no Admin (lista + filtros + cartões de resumo + detalhe com ações) e **card simples no Dashboard** (críticos abertos, abertos, novos 24h, link para a central).

**Por quê.** Visibilidade acionável sem depender de logs nem do dashboard do Hangfire; dedup no banco (índice único parcial) como árbitro de corridas entre múltiplas fontes; espelho de issue dá uma porta única de entrada sem duplicar a fonte de verdade (a issue continua sendo o problema a corrigir; o alerta é a notificação). Latência ≤ 15 min é aceitável na v1 (sem realtime).

**Consequências.** Migration **`AddOperationalAlerts`** (gerada e **aplicada em dev**): tabela `OperationalAlerts` + índice único parcial `UX_OperationalAlerts_DedupKey_Active`. Novos: `OperationalAlert`/serviço/detecção/repositório/queries, controller `api/admin/operational-alerts`, job + filtro no Worker, permissões `ViewOperationalAlerts`/`ManageOperationalAlerts`, ações de auditoria. `ShippingFallbackOveruse` previsto como `Info` opcional. Fora de escopo: notificações push/e-mail de alerta, tabela de histórico de jobs, escopo de Manage por domínio. Ver `operations.md`, `worker.md`, `security.md`.

---

## ADR-042 — Reconciliação Financeira / Fechamento (`FinancialReconciliationRun`/`Item`)

**Contexto.** A loja sabia o que **vendeu/aprovou internamente**, mas não tinha como comparar com o que o **gateway efetivamente confirmou/liquidou**. Não existia no domínio qualquer noção de **taxa**, **valor líquido**, **estorno como montante**, **chargeback** ou **liquidação** — `refund` era só um status, não um valor. Faltava responder: quanto vendemos, quanto o gateway confirmou, quanto recebemos líquido, quanto foi taxa, o que diverge e quais pagamentos precisam de revisão. **Atenção à colisão de nomes:** já existe "reconciliação de cobrança incerta" (ADR-039, por pagamento, via `reconcile-pending-payments`) — esta feature é o **fechamento por período** (settlement), batizado **Reconciliação Financeira** para não confundir.

**Decisão.** Dois agregados: **`FinancialReconciliationRun`** (execução por período/provider, com os TOTAIS) e **`FinancialReconciliationItem`** (divergências). Um **motor** (`IFinancialReconciliationService`) compara a **fonte interna** (pagamentos do período) com a **externa** (extrato do gateway via `IPaymentReconciliationProvider`) e:
1. **Taxa ≠ erro** — separa explicitamente bruto, taxa e líquido. `GrossDifference = InternalGross − ProviderGross`; `NetDifference = InternalGross − ProviderFees − ProviderNet` (zero quando tudo casa, mesmo com taxa). Diferença explicada por taxa **não** é divergência; tolerância de centavos configurável absorve arredondamento.
2. **Classificação** (`FinancialDivergenceType`): `AmountMismatch`, `StatusMismatch`, `MissingInProvider`, `MissingInternally`, `FeeMismatch`, `RefundMismatch`, `ChargebackDetected`, `ProviderPending`/`InternalPending`, `LateApproved`, `DuplicatePayment`. Casamento por `ExternalPaymentId` e, na ausência (caminho atual do vault), por referência de pedido (`OrderNumber`). Pendência recente **não** é divergência.
3. **Persistência enxuta** — só **divergências** viram `Item`; conciliados corretamente entram apenas nos agregados do Run (`PersistMatchedItems=false`, configurável). Idempotência do motor por índices únicos parciais `(Run,Payment)` e `(Run,ExternalPaymentId)`.
4. **Provider abstrato** — `IPaymentReconciliationProvider` + `ExternalPaymentReconciliationRecord` (multi-provider pronto). v1 usa `FakePaymentReconciliationProvider` (deriva o extrato dos pagamentos internos + cenários injetáveis para teste). **Mercado Pago real fica fora da v1** (sem credenciais/escopo aprovado), mas o motor não muda ao plugá-lo.
5. **Sinais** — divergência **crítica** emite `OperationalAlert` (`FinancialReconciliationDivergence`, dedup por pagamento/id externo); divergência que **impacta o fluxo do pedido** (faltante, chargeback, duplicidade, status/estorno) abre `OrderOperationalIssue` (`FinancialReconciliationDivergence`) quando há pedido. Nem toda divergência financeira vira issue.
6. **RBAC + auditoria** — `ViewFinancialReconciliation`/`ManageFinancialReconciliation` para **Administrator e Financeiro**; **Auditor não tem acesso** (segregação: dados financeiros sensíveis fora da trilha). Execução manual e revisão/ignore/resolve geram `AdminAuditLog`.
7. **Job diário** — `financial-reconciliation-daily` fecha o dia anterior, **desabilitado por config** (`FinancialReconciliation:DailyJob:Enabled=false`); execução manual pela tela é o fluxo da v1. Idempotente por período/provider.

**Por quê.** Operação financeira real precisa enxergar a "verdade do dinheiro" (bruto × líquido × taxa × divergência) separada do pagamento; a taxa é custo esperado, não erro; manter o fechamento separado do `Payment` evita poluir o agregado e prepara contas a receber/DRE/extrato futuros. O provider abstrato + fake deixa o sistema vendável (cliente pluga o gateway real depois). Valores em `Money`/decimal, padrão do projeto.

**Consequências.** Migration **`AddFinancialReconciliation`** (gerada e **aplicada em dev**): tabelas `FinancialReconciliationRuns`/`FinancialReconciliationItems` + índices (incl. únicos parciais de idempotência). Novos: agregados/enums, motor + provider + fake, repositório, DTOs/queries/commands, controller `api/admin/financial-reconciliation`, job diário (desabilitado), permissões, ações de auditoria, tipos novos em `OperationalAlertType`/`OperationalIssueType`, tela Admin (Financeiro → Reconciliação). Fora de escopo (arquitetura preparada): Mercado Pago real, importação/exportação de extrato, contas a receber/DRE/fluxo de caixa, conciliação bancária, multi-moeda, estorno parcial. Ver `payment.md`, `operations.md`, `database.md`, `api.md`, `security.md`, `worker.md`.

---

## ADR-043 — Job diário de consistência (`DailyConsistencyCheckJob`)

**Contexto.** Existiam várias rotinas rápidas de auto-correção (expirar pedido sem pagamento `*/5min`, retry de frete `*/5min`, retry de estorno `*/10min`, reconciliar cobrança `*/5min`, limpar reserva `*/1min`) e detecções que viram alerta (`detect-operational-alerts` `*/15min`) ou issue (`detect-stuck-orders`). Faltava uma **rede de segurança diária** que (a) reexecutasse as rotinas idempotentes como catch-all, (b) detectasse **lacunas** não cobertas (reserva órfã em pedido terminal, pedido terminal com pagamento aprovado, pagamento aprovado duplicado, `RequiresManualReview` parado, reserva consumida sem movimento, issue aberta sem alerta) e (c) produzisse um **resumo classificado** por execução.

**Decisão.** `IConsistencyCheckService` (orquestrador) + `DailyConsistencyCheckJob` (Hangfire `0 3 * * *`, `[DisableConcurrentExecution]`, **desabilitável por config**). **Não reimplementa** lógica: **reusa** serviços idempotentes existentes (`IResilienceMaintenanceService`, `IInventoryReservationService`, `IShipmentService`, `IPaymentRefundService`, `IOperationalIssueService`, `IOperationalAlertService`) e adiciona apenas detecções novas via `IConsistencyCheckQueries` (read-only).
- **Classificação obrigatória** por inconsistência: `NoOp / AutoFixed / IssueCreated / AlertCreated / RetryScheduled / ManualReviewRequired / Failed` (`ConsistencyAction` + `ConsistencyCheckSummary`, logado, **sem tabela**).
- **Só auto-corrige o determinístico e seguro** (expirar AwaitingPayment vencido, liberar reserva órfã/expirada, retry de frete/estorno/reconciliação idempotentes). **Nunca** cobra, baixa estoque, aprova pagamento ou cria frete em duplicidade; **nunca reabre pedido cancelado**; **nunca** define status financeiro sem confirmação externa.
- **Casos ambíguos/financeiros/estoque incerto** → `OrderOperationalIssue` + `OperationalAlert` (revisão manual), nunca correção automática. **R12** (reserva consumida sem `InventoryMovement`) é **só detecção/alerta** — sem lançamento retroativo no livro-razão.
- **Catch-all configurável** por flags (`RetryShipmentsInDailyJob`/`RetryRefundsInDailyJob`/`ReconcilePaymentsInDailyJob`); o diário **não substitui** os jobs rápidos.
- **DryRun** (`ConsistencyCheck:DryRun=true`): detecta, conta e loga, **sem mutar** estado nem criar issue/alerta (catch-all pulado).
- **Idempotência**: status guards (`CanTransitionTo`), dedup de issue (`GetOpenByOrderAndType`), dedup de alerta (`DedupKey` + índice único parcial), `InventoryMovement.DedupKey`, `xmin`; rodar 2× não duplica nada.
- **Batch + isolamento por item** (try/catch + `DiscardChanges`), `MaxAutoFixPerRun`, `runId`/`correlationId` nos logs (sem dado sensível). Falha de auto-fix → alerta `ConsistencyAutoFixFailure` (único tipo novo).

**Por quê.** Operação real exige uma varredura diária que garanta "tudo consistente ou escalado", sem ser uma segunda fonte de verdade nem repetir lógica de domínio. Reusar serviços idempotentes mantém SOLID e evita risco financeiro/estoque. Auto-corrigir só o seguro e escalar o resto é o que torna o saneamento confiável e vendável.

**Consequências.** **Sem migration** (origem via `OperationalAlert.Source="ConsistencyCheck"` + `metadataJson`/`correlationId` da issue). Novos: `IConsistencyCheckService`/impl, `IConsistencyCheckQueries`/impl, `DailyConsistencyCheckJob`, `ConsistencyCheckOptions`, `ConsistencyAction`/`ConsistencyCheckSummary`, tipo de alerta `ConsistencyAutoFixFailure`, chaves de dedup. Sem endpoint/UI na v1 (a Central de Alertas filtra por `Source`). Fora de escopo (preparado): correção retroativa de estoque, reabertura automática, aprovação sem provider, execução manual via Admin, tabela `ConsistencyCheckRun`. Ver `operations.md`, `worker.md`.

---

## ADR-044 — Proteção contra erro humano e confirmações reforçadas

**Contexto.** O sistema será vendido a terceiros e operado por pessoas. Ações administrativas sensíveis (cancelar pedido, estornar, ajustar estoque, resolver alerta crítico) eram tecnicamente corretas e idempotentes, mas **fáceis de disparar por engano**: cancelamento/estorno com motivo opcional e sem confirmação, ajuste manual sem prévia do saldo nem proteção contra saída acidental grande ou contra dado desatualizado, preço/cupom com brechas (preço zero, percentual 0), e nota opcional ao resolver/ignorar alerta crítico. O risco não era de consistência de dados (o domínio já protege), mas de **erro operacional** e de mensagens pouco claras.

**Decisão.** Uma camada de proteção contra erro humano, com o **backend como fonte final** (o frontend só melhora a UX):

- **Estoque nunca negativo (reforçado).** O domínio já bloqueava (`DecreaseStock`/`EnsureCanBeSold`). Adicionado **controle de concorrência otimista `xmin`** em `Product` (`UseXminAsConcurrencyToken`, coluna de sistema — sem schema change) → `DbUpdateConcurrencyException` vira 409 "O estoque foi alterado por outra operação. Atualize a página." O ajuste manual aceita `ExpectedCurrentStock` (rejeita dado desatualizado com `code=stock_conflict`) como proteção de UX **antes** do `xmin`.
- **Ajuste manual protegido.** Motivo obrigatório (já existia), quantidade > 0, **prévia atual → ajuste → final** no Admin, bloqueio de saldo final negativo na UI e no backend, e **confirmação reforçada para "saída grande"** (decremento ≥ 50% do físico atual **ou** que zera o estoque) via `ConfirmLargeDecrease` (`code=stock_large_decrease_confirmation`). **Idempotência** opcional por `Idempotency-Key` (scope `StockAdjust`) — duplo clique não aplica duas vezes.
- **Cancelamento administrativo.** `CancelOrderCommand` ganha `IsAdministrative` (definido pela controller a partir do papel) + `ConfirmationText`. Admin precisa de **motivo obrigatório** e **digitar o número do pedido**; o cliente cancelando o próprio pedido continua sem essas exigências. Confirmação errada → 409 `code=confirmation_required`.
- **Estorno.** `RefundOrderCommand` ganha `ConfirmationText`; **motivo obrigatório** + **digitar o número do pedido**. Mensagens dedicadas: `code=already_refunded` (já estornado) e `code=refund_already_pending` (estorno em andamento), em vez do genérico "apenas aprovados".
- **Preço/Cupom.** Preço (e promocional, quando informado) **> 0** (produto gratuito é evolução futura). Cupom percentual **1–100** (zero bloqueado). Validado no domínio **e** nos validators.
- **Alertas críticos.** Resolver/ignorar `OperationalAlert` de severidade `Critical` exige **nota** (`code=note_required`), com aviso de que a ação só marca o alerta — não corrige o pedido/pagamento. Issues já exigiam motivo/resolução.
- **Mensagens claras.** `BusinessRuleException` ganha `Code` opcional, propagado no campo `code` do ProblemDetails (`BusinessRuleCodes`). O frontend reage ao código (ex.: confirmação reforçada) sem depender do texto.
- **Admin (UX).** Componente reutilizável `DangerousActionDialog` (impactos + motivo + digitar identificador), usado em cancelamento e estorno; `StockAdjustmentForm` com prévia/bloqueios; nota obrigatória no alerta crítico. Botões críticos em `loading` e desabilitados até a confirmação válida.

**Por quê.** Operação real envolve cliques errados em pedido/pagamento errado. Confirmar digitando o número do pedido reduz drasticamente o "agi no registro errado"; exigir motivo cria trilha e faz o operador pensar; a prévia de estoque e a confirmação de saída grande evitam zerar estoque por engano; o `xmin` evita gravar sobre saldo defasado; mensagens com `code` permitem UX específica e amigável. Validar tudo no backend garante que nem o modal nem chamadas diretas à API permitem bypass — requisito para vender o produto com baixo vínculo de manutenção.

**Consequências.** **Migration `AddProductConcurrencyToken`** (mapeia `xmin`; **sem alteração física de schema** — `Up`/`Down` vazios) criada e **aplicada localmente**. Mudou o **contrato** de cancelamento/estorno (motivo/confirmação) e do ajuste de estoque (campos opcionais) — testes e o Admin foram atualizados. `AdminAuditLog` continua registrando todas as ações críticas; idempotência preservada (máquina de estados em cancel/estorno + `Idempotency-Key` no ajuste). **Fora de escopo (arquitetura preparada):** maker-checker / aprovação em duas pessoas, 2FA para ação crítica, permissão granular por ação, captcha, assinatura digital. Ver `api.md`, `security.md`, `operations.md`, `database.md`.

---

## ADR-045 — LGPD: privacidade, exclusão de conta e anonimização básica

**Contexto.** O produto será vendido a terceiros e opera com dados pessoais reais (nome, e-mail, telefone, documento, endereços). A LGPD exige transparência, base de consentimento e o direito de exclusão. Mas pedido é documento histórico (ADR-037) e há obrigações fiscais, financeiras, antifraude e de auditoria — **hard delete cego quebraria tudo isso**. Já havia `AcceptsMarketingEmails` e soft delete (ADR-038, explicitamente "não é anonimização"), mas faltavam: aceite de termos/política, estado de anonimização e um fluxo de exclusão.

**Decisão (v1 técnica — não substitui revisão jurídica).**
- **Anonimização ≠ soft delete.** Novo estado `Customer.IsAnonymized` (distinto de `IsDeleted`). Login bloqueado de forma **derivada** por `CanLogin = !IsAnonymized && !IsDeleted` (sem coluna nova). Não setamos `IsDeleted` na anonimização — conceitos separados.
- **Fluxo com aprovação do Admin (Opção B).** O cliente solicita; cria-se um `DataPrivacyRequest` (`AccountDeletion`, `Pending`); o Admin aprova (→ anonimiza → `Completed`) ou rejeita (motivo obrigatório → `Rejected`). Há pedidos/pagamentos/estornos em jogo — não anonimizamos sem revisão. Índice **único parcial** `(CustomerId) WHERE Status=Pending` garante no máximo uma pendência.
- **Confirmação reforçada.** O cliente digita **`EXCLUIR MINHA CONTA`** (validado no front **e** no backend — `code=confirmation_required`). Sem senha na v1.
- **Anonimização idempotente e transacional** (`ICustomerAnonymizationService`): se já anonimizado, no-op. Mascarra nome (`Cliente Anonimizado`), e-mail (`deleted-customer-{id}@anonymous.local` — por-id, não viola o índice único parcial de e-mail), telefone (placeholder), documento/tipo→null; **invalida** PasswordHash + tokens (reset/confirmação) → sessões futuras bloqueadas; **revoga marketing**; **remove endereços salvos** (owned), **limpa carrinho** e **wishlist**, **encerra recuperação de carrinho**. Não comita — o handler de aprovação é dono da transação.
- **Preservado por obrigação legal/operacional:** `Order`/snapshots (ADR-037), `Payment`, `Invoice`, `InventoryMovement`, `FinancialReconciliation`, `AdminAuditLog`. No Admin, pedido/solicitação de cliente anonimizado mostra badge **"Cliente anonimizado"**.
- **Consentimentos no cadastro.** `RegisterCommand` passa a exigir `AcceptedTerms == true` (Termos + Política, com versão de `PrivacyOptions`) e `AcceptsMarketing` opt-in **explícito** (não pré-marcado). Clientes legados **não** são forçados a reaceitar (campos nulos; evolução futura). Área "Privacidade e dados" permite ver consentimentos e ligar/desligar marketing.
- **Sessões/JWT.** O token JWT é stateless e de curta duração; não há refresh token persistido. Anonimização anula senha/códigos e bloqueia novos logins; **tokens já emitidos expiram naturalmente** (denylist fica fora da v1 — limitação documentada).
- **RBAC.** Novas permissões `ViewDataPrivacy`/`ManageDataPrivacy`. **Administrator** gerencia (aprovar/rejeitar/anonimizar); **Auditor** só visualiza (segregação); demais sem acesso.
- **Login anti-enumeração mantido.** O login segue retornando 401 genérico; cliente anonimizado não é achável pelo e-mail original e tem `CanLogin=false`.

**Por quê.** Equilibra o direito à exclusão com integridade fiscal/financeira/auditoria: anonimiza o **dado pessoal do cadastro** e preserva o **documento histórico** do pedido. Aprovação pelo Admin evita exclusão acidental num e-commerce com obrigações. Anonimização idempotente/transacional evita estados inconsistentes. Validar termos/confirmação no backend impede bypass via API.

**Consequências.** **Migration `AddDataPrivacy`** (tabela `DataPrivacyRequests` + colunas LGPD no `Customers` + índice único parcial de pendência) criada e **aplicada localmente**. `RegisterCommand` mudou de contrato (aceite obrigatório) — testes/fixtures e os formulários (signup + checkout convidado) atualizados. **Limitações da v1 (preparado para evoluir):** exportação de dados (DataExport), CMP/cookie banner, retenção legal por tipo, anonimização de logs antigos/fiscal avançada, hard delete de pedidos, confirmação por e-mail/2FA, denylist de JWT, workflow jurídico. **Os textos de `/privacy` e `/terms` são placeholder e devem ser revisados por profissional jurídico.** Ver `privacy.md`, `api.md`, `database.md`, `security.md`, `operations.md`.

---

## ADR-046 — Feature Flags e Kill Switch Operacional

**Contexto.** Já existiam vários toggles em `appsettings` (`Resilience.PaymentWebhookEnabled`, `ConsistencyCheck.Enabled`, `OperationalAlerts.Enabled`, `ShippingQuote.Fallback.Enabled`…), mas **todos exigem deploy/restart** e não há UI. Em operação real é preciso reagir a incidentes em runtime: gateway de pagamento instável, provider de frete fora do ar, logística indisponível. Faltava um kill switch operacional, auditável e seguro.

**Decisão.**
- **Flag operacional ≠ configuração técnica.** `FeatureFlag` (chave booleana de OPERAÇÃO, com categoria/criticidade/auditoria) é distinta de timeouts/chaves/modos de provider (que seguem em `appsettings`).
- **Persistência + catálogo + cache.** Tabela `FeatureFlags`; catálogo canônico em código (`FeatureFlagCatalog`) é a fonte de nome/descrição/categoria/**default** (espelha o appsettings de bootstrap) e marca o que é **público**. `IFeatureFlagService` (singleton) lê com **cache em memória (TTL 30s)** via snapshot imutável, resolvendo o repositório scoped por demanda. **Default seguro:** flag ausente/banco indisponível → default do catálogo (nunca desliga checkout nem liga algo perigoso silenciosamente). Seeder idempotente no startup cria as ausentes e sincroniza metadados **sem** tocar no valor operacional.
- **3 kill switches integrados de verdade (v1):** **(1) Pagamento** — `Payments.Enabled` + `Payments.FastCheckoutEnabled` barram a etapa de pagamento em `CreatePaymentCommand` (→ 409 `feature_disabled`); a Store esconde/desabilita o botão "Confirmar pedido". **(2) Frete** — `Shipping.QuoteProviderEnabled` (desligado, não chama o provider) + `Shipping.FallbackEstimatedQuoteEnabled` (usa frete estimado; senão bloqueia a cotação) em `ResilientShippingService`. **(3) Envio automático** — `Shipping.AutomaticShipmentCreationEnabled` impede a criação no `PaymentApprovalService` (abre `OrderOperationalIssue.AutomaticShipmentDisabled` informativa, **não** erro técnico) e faz o Worker de retry **não insistir**.
- **Kill switch ≠ erro técnico.** Quando desligado de propósito: sem retry, sem issue de falha, sem spam; só uma issue/alerta informativo. Flag **crítica** desligada gera `OperationalAlert` (`FeatureFlagDisabled:{key}`, Warning); religar **auto-resolve** o alerta.
- **Demais flags preparadas (seedadas + UI + auditáveis, comportamento não integrado na v1):** `Emails.*`, `Jobs.*`, `Store.CheckoutEnabled/CartEnabled/MaintenanceModeEnabled`. Documentadas como "preparadas".
- **Admin/Store/Auditoria/RBAC.** Tela "Controles Operacionais" (toggle, badge crítica, motivo obrigatório em crítica, último autor). Endpoints `GET/PUT /api/admin/feature-flags`. Bloco `operational` **só com flags públicas** em `GET /api/store-settings/public` (Store nunca recebe a lista interna). Toda alteração gera `AdminAuditLog` (`FeatureFlagChanged`). RBAC: `ViewFeatureFlags` e `ManageFeatureFlags` **restritas ao Administrator** (ver emenda 2026-06-30 abaixo).
- **Webhook de pagamento fora da v1** (segue só `Resilience.PaymentWebhookEnabled` em appsettings): desligar processamento sem estratégia de reprocessamento robusta pode gerar divergência financeira.

**Por quê.** Reagir a incidentes sem deploy é requisito de operação real e de produto vendável. Persistir + cachear + default seguro evita acoplamento e comportamento perigoso. Distinguir kill switch de erro técnico evita poluir alertas/retries. Expor só flags públicas e validar no backend mantém segurança (o front nunca é a barreira).

**Consequências.** **Migration `AddFeatureFlags`** (tabela + único em `Key` + índices) criada e **aplicada localmente**. Propagação entre processos (API × Worker) ocorre por TTL (≤30s) — realtime fica fora de escopo. Novos: `FeatureFlag`/`FeatureFlagCategory`, `FeatureFlagKeys`/`FeatureFlagCatalog`, `IFeatureFlagService`/seeder, `IFeatureFlagRepository`, comandos/queries, `AdminFeatureFlagsController`, bloco `operational` no público, `AdminAuditAction.FeatureFlagChanged`, `OperationalAlertType.FeatureFlagDisabled`, `OperationalIssueType.AutomaticShipmentDisabled`, `FeatureDisabledException`→409 `feature_disabled`. **Fora da v1 (preparado):** flags por usuário/percentual/tenant, A/B testing, remote config externo, agendamento de flag, realtime, kill switch de webhook. Ver `feature-flags.md`, `operations.md`, `payment.md`, `shipping.md`, `worker.md`.

**Emenda (2026-06-30).** A tela "Controles Operacionais" deixa de ser visível ao Auditor: `ViewFeatureFlags` passa a ser **exclusiva do Administrator** (antes Administrator + Auditor). Motivo: os kill switches são controle operacional, não item de auditoria; o Auditor mantém visibilidade de Auditoria e LGPD. `ManageFeatureFlags` segue só Administrator. Alinhado o espelho RBAC do frontend (`permissions.ts`). A central de **Alertas Operacionais** (`ViewOperationalAlerts`) permanece inalterada para o Financeiro (e demais roles operacionais).

---

## ADR-047 — Exportação de Dados no Admin (CSV/XLSX)

**Contexto.** O Admin precisa baixar planilhas (pedidos/clientes/produtos) para conferência, fechamento e operação — para análise externa e ERP/planilha. As listagens existentes têm filtros e projeções leves, mas não havia exportação. Risco: vazamento de dados pessoais (LGPD), arquivos gigantes, exposição de dados sensíveis.

**Decisão.**
- **Síncrono na v1** (Admin clica e baixa na hora) com **limites seguros**, preparando a arquitetura (interfaces `IAdminDataExportService` + writers + `ExportFormat`) para exportação assíncrona futura.
- **3 domínios:** Pedidos, Clientes, Produtos. **2 formatos:** CSV (escritor próprio — UTF-8+BOM, delimitador `;`, escape RFC-4180, pt-BR) e XLSX (**ClosedXML** — cabeçalho/auto-filter/freeze/largura; dependência gerenciada justificada).
- **Read-side dedicado** (`IAdminExportQueries`): projeções `AsNoTracking` direto para `*ExportRow`, `Take(max+1)` para detectar excesso, **lookups em lote** (pagamento/frete/issue/anonimização do pedido) — sem N+1 nem carregar agregados. Datas normalizadas para UTC (timestamptz).
- **Limites/perf (`AdminExports` options):** pedidos/clientes 10.000, produtos 20.000; **pedidos exigem período** (`dateFrom`+`dateTo`) ≤ `MaxOrderExportPeriodDays` (366). Acima do limite → 409 `export_limit_exceeded` com mensagem para refinar.
- **RBAC dedicado:** `ExportOrders`/`ExportCustomers`/`ExportProducts` (export tem risco maior que ver). Administrator todas; Support (clientes+pedidos), Finance (pedidos), Logistics (produtos+pedidos); **Auditor não exporta** (segregação).
- **LGPD:** sem dados de cartão/tokens/secrets/metadata. Cliente **anonimizado** → mascarado (nome "Cliente Anonimizado", sem e-mail/telefone/documento), inclusive nos **pedidos** (join ao Customer atual). **Documento (CPF/CNPJ) só para Administrator**. Snapshots históricos do pedido preservados, mas a identificação do cliente anonimizado é mascarada na exportação.
- **Auditoria:** toda exportação gera `AdminAuditLog` (`DataExported`) com tipo/formato/filtros/linhas/`containedPersonalData` — **sem** as linhas exportadas.
- **Endpoints:** `GET /api/admin/exports/{orders|customers|products}?format=csv|xlsx&...` retornando o arquivo direto (`FileContentResult`). `format` em allowlist.
- **Admin FE:** botão "Exportar" (CSV/Excel) em Pedidos/Clientes/Produtos respeitando os filtros atuais; loading/anti-duplo-clique; erro claro (limite/período/permissão); visível só com a permissão.

**Por quê.** Síncrono cobre o caso real (planilhas filtradas) com simplicidade e baixo risco quando há limite + período obrigatório. Projeção/`AsNoTracking`/batch garante performance. RBAC dedicado + máscara LGPD + auditoria + ausência de dados sensíveis tornam a exportação segura e vendável.

**Consequências.** **Sem migration** (sem histórico de exportação — usa `AdminAuditLog`). Nova dependência **ClosedXML** (Infra). `InternalsVisibleTo` adicionado ao Application (testes do serviço interno). Novos: `IAdminDataExportService`+impl, `IAdminExportQueries`+impl, `ICsvExportWriter`/`IExcelExportWriter`+impls, `*ExportRow`/filtros, `AdminExportsController`, permissões `Export*`, `AdminAuditAction.DataExported`, `AdminExportOptions`, exceptions `export_limit_exceeded`/`export_disabled`. **Fora da v1:** exportação assíncrona/histórico/download posterior, agendamento/e-mail, itens-por-linha (aba `Itens`), colunas inexistentes (slug/peso/dimensões/último login), mascaramento/permissão por coluna. Ver `exports.md`, `api.md`, `security.md`, `operations.md`, `privacy.md`.

---

## ADR-048 — Validação de regras de negócio, flags efetivas e prontidão de venda da V1

**Contexto.** A V1 será vendida para PMEs e precisa parecer um produto: regras claras, fluxos previsíveis e mensagens profissionais. Uma auditoria identificou três riscos: (G1) feature flags que aparecem no Admin mas **não têm efeito real** (botão que "mente"); (G2) o storefront **só** bloqueava pagamento, ignorando manutenção/checkout/carrinho já presentes no payload público; (G3) jobs do worker não respeitavam suas flags. Faltava também documento central de regras de negócio e a janela de cancelamento pelo cliente não estava formalizada.

**Decisão.**
- **Flags efetivas vs. planejadas.** Catálogo passa a marcar `NotYetEffective`/`IsImplemented`; o DTO expõe `isImplemented`; `SetFeatureFlagCommand` **rejeita** alterar flag planejada (`feature_not_implemented`). No Admin elas aparecem como **"Planejada"** (aviso "sem efeito nesta versão", toggle desabilitado). Princípio: **nunca vender um botão que aparenta desligar algo sem fazer nada**.
- **Efetivas na V1:** Pagamento (Enabled/FastCheckout — já), Frete (QuoteProvider/Fallback/AutomaticShipmentCreation — já) e, **novas nesta fase:** `Store.CheckoutEnabled`, `Store.CartEnabled`, `Store.MaintenanceModeEnabled` (barreira de servidor em `CreateOrderFromCartCommand`/`AddItemToCartCommand` + UX no storefront) e os 5 **jobs** (cada job checa sua flag e pula quando desligada).
- **Planejadas (Futuro):** `Payments.RefundsEnabled`, `Shipping.ShipmentCreationEnabled`, `Emails.*` (4) — visíveis como roadmap, não alteráveis.
- **Storefront respeita a loja.** Banner global de manutenção; `CheckoutPage`/`CartPage` bloqueiam com mensagem por motivo; `ProductDetailPage` desabilita adicionar/compra expressa. Backend é a barreira real.
- **Janela de cancelamento do cliente.** O cliente cancela **somente antes do envio** (`Order.CanBeCanceledByCustomer`); após `Shipped` → 409 `order_already_shipped` com mensagem de suporte. O **admin** mantém regra própria (motivo + número do pedido — ADR-044). O storefront espelha via `CANCELABLE_ORDER_STATUSES`.
- **`Order.UpdatedAt`.** Última atividade do pedido (transição/rastreio), para relatórios/ord– sem varrer histórico. Migration `AddOrderUpdatedAt` (linhas existentes recebem `UpdatedAt = CreatedAt`).
- **Documentação de produto.** Novos `docs/business-rules.md` (mapa completo com intuito/status/mensagens/risco/testes/bloqueia-venda), `docs/e2e-flows.md` e `docs/testing/e2e-plan.md`.

**Por quê.** Vendabilidade exige honestidade operacional (flags reais ou claramente futuras), previsibilidade (manutenção/checkout funcionam mesmo) e transparência (cada regra declara seu intuito e mensagem). O webhook de pagamento real e a exportação LGPD do titular permanecem **fora da V1** (documentados como roadmap): desligar webhook exige estratégia de armazenamento/reprocessamento.

**Consequências.** Migration `AddOrderUpdatedAt` aplicada. `CreateOrderFromCartCommand` e `AddItemToCartCommand` passam a depender de `IFeatureFlagService`; 5 jobs do worker idem. Novo `code` `feature_not_implemented`; `order_already_shipped` em `BusinessRuleCodes`. Telefone anonimizado permanece como placeholder (NOT NULL) — nullable fica no roadmap. Ver `business-rules.md`, `e2e-flows.md`, `testing/e2e-plan.md`, `feature-flags.md`.

---

## ADR-049 — Logs Estruturados (JSONL) com Correlação Cruzada

**Contexto.** O sistema já usava Serilog, mas só com sink de **Console em texto** e um
`CorrelationIdMiddleware` que publicava o id apenas no `LogContext` (HTTP). Faltava: saída
**estruturada em arquivo** pesquisável, **correlationId acessível** a handlers/serviços/Worker
(para cruzar pedido↔pagamento↔frete↔estoque↔job), correlação no **ProblemDetails**, padrão de
**campos/eventos** e **sanitização**. Necessidade central: abrir um pedido e achar nos logs
todo o seu rastro técnico.

**Decisão.**
- **Manter Serilog**; adicionar `Serilog.Sinks.File` + `Serilog.Formatting.Compact`
  (`CompactJsonFormatter` = JSONL). Console permanece (Dev). Helper compartilhado
  `AddStructuredFileLogging` (Infra) usado por API e Worker.
- **Um arquivo por processo**, rotação diária + retenção 14 + teto 100MB, configurável por
  `appsettings` (`LoggingFiles`): `logs/backend-*.jsonl` e `logs/worker-*.jsonl`. `logs/` no `.gitignore`.
- **CorrelationId end-to-end:** abstração `ICorrelationContext` sobre `AsyncLocal` (HTTP +
  Worker). Middleware valida/reutiliza/gera o `X-Correlation-Id`, devolve no header, publica em
  `LogContext`/`HttpContext.Items`/`ICorrelationContext`. `CorrelationJobFilter` (Hangfire) gera
  id por job, publica `JobName`/`JobRunId` e loga `job.started/completed/failed` (durationMs).
- **ProblemDetails** ganha `correlationId`; Store e Admin exibem como **"Código de suporte"**
  (sem stack trace/exception). Frontend já gerava/lia `X-Correlation-Id` no `apiClient`.
- **Padrões:** `LogFields` (nomes canônicos de propriedade) + `LogEvents` (nomes estáveis de
  evento) + helper `ILogger.LogEvent` (campos como propriedades, não no texto).
- **Sanitização:** `SensitiveDataDestructuringPolicy` (redige propriedades sensíveis de objetos
  `Store.*`) + `LogSanitizer` (mascara e-mail/documento, encurta exceção). Regra: logar IDs, não PII.
- **1ª leva instrumentada:** checkout, pagamento, webhook, frete/shipment, estoque e jobs.
- **Log × Auditoria × Alerta:** papéis distintos; log **não** substitui `AdminAuditLog`. Compartilham
  `correlationId` (entidades já têm a coluna).

**Por quê.** JSONL em arquivo dá busca/cruzamento imediatos (grep/jq) com custo mínimo e
**prepara** a migração para App Insights/OTel/ELK/Loki/Datadog sem reescrever a aplicação
(campos e eventos padronizados). AsyncLocal unifica a correlação em HTTP e Worker.

**Consequências.** Sem migration (entidades já tinham `CorrelationId`). Novas deps
`Serilog.Sinks.File` 5.0.0 + `Serilog.Formatting.Compact` 2.0.0 (compatíveis com Serilog 3.1.1).
Handlers de checkout/estoque e os 5 jobs com flag passam a depender de `ILogger`. Corrigido um
latente: `Order.Create` usava dois `DateTime.UtcNow` para Created/Updated. **2ª leva:** eventos de
e-mail/LGPD/flags/issues-alerts + jobs secundários; carimbar correlationId em entidades criadas
fora do HTTP. Ver `observability.md`, `operations.md`, `security.md`, `architecture.md`, `worker.md`.

---

## ADR-050 — Promoções e conteúdo editável da vitrine

**Contexto.** O storefront já consumia identidade white-label (`StoreSettings`: nome/logo/hero/cores)
e, na fase anterior, faixa de aviso + parcelamento. Faltava ao admin **gerir o conteúdo promocional
da home** sem deploy: banners do carrossel, faixas promocionais, um modal temporizado e a **curadoria**
de quais produtos aparecem nas seções "Ofertas"/"Em destaque". O preço/desconto continua no cadastro
do produto (fonte única) — aqui o foco é conteúdo visual + seleção.

**Decisão.**
- **Dois agregados novos** em `Store.Domain/Promotions`: `StorefrontBanner` (coleção; `BannerPlacement`
  Hero|PromoStrip|Modal; título/subtítulo/CTA/link/imagem por upload; janela `StartsAt/EndsAt`;
  `IsEnabled`; `SortOrder`; `ModalDelaySeconds` só p/ Modal; invariantes de link interno/http e janela)
  e `FeaturedProduct` (curadoria: `FeaturedSection` Offers|Featured + `ProductId` + `SortOrder`; índice
  único `(Section, ProductId)`).
- **Imagem por banner** reusa `IFileStorageProvider`+`IImageProcessor` (WebP), key fixa
  `promotions/{id}.webp` versionada na URL (cache-bust), como os assets da loja.
- **Curadoria como reconciliação** (não recriar): mantém os que ficam (reordena via `Reorder`), remove
  os que saíram, adiciona os novos — evita violar o índice único quando um produto permanece. Resolve
  produtos em `ProductSummaryDto` reaproveitando `ProductFavoriteMapper`; produtos inativos/removidos
  são omitidos no público (e rejeitados ao salvar).
- **API** `PromotionsController`: público `GET /promotions/public` (banners ativos agrupados) e
  `GET /promotions/public/featured` (seções resolvidas); admin CRUD de banners + upload + `PUT featured`.
- **RBAC** `ViewPromotions`/`ManagePromotions` (ADR-050) — só Administrator na v1 (herança automática).
  Auditoria: `PromotionCreated/Updated/Deleted` + `FeaturedProductsUpdated`, `AuditedEntityType.Promotion`.
- **Storefront** consome com **fallback**: hero vira carrossel (`embla`) só quando há banners (senão o
  hero estático com busca); faixas e seções idem; modal temporizado some por sessão (`sessionStorage`).
- **Admin** tela `/promotions` (menu "Promoções"): lista de banners por posição (criar/editar/excluir +
  upload) e curadoria por seção (buscar/adicionar/reordenar/remover).

**Por quê.** Separar conteúdo (banners/curadoria) de preço (produto) evita dupla fonte de verdade.
Fallback automático mantém a home boa mesmo sem nenhum banner cadastrado. Reconciliação da curadoria
respeita o índice único sem dois SaveChanges.

**Consequências.** Migration `AddStorefrontPromotions` (tabelas `StorefrontBanners`/`FeaturedProducts`)
criada e aplicada. Novo método `IProductRepository.GetByIdsAsync`. Sem libs novas (embla já existia).
Modal/curadoria são por loja (singleton lógico de conteúdo). Futuro: agendamento avançado, segmentação,
A/B; hoje a janela `StartsAt/EndsAt` já permite programar campanhas.

---

## ADR-051 — SEO editável por página (metadata nativa do React 19)

**Contexto.** O storefront não tinha controle de `<title>`/`description`/Open Graph por página —
ruim para busca e compartilhamento. O admin precisava editar isso "do jeito que achar melhor",
em tela e menu próprios.

**Decisão.**
- **Coleção `SeoSetting`** (`Store.Domain/Seo`) keyed por `PageKey` de um catálogo fechado
  (`SeoPages`: `home`, `catalog`, `product`); índice único no `PageKey`. Campos opcionais
  `Title`/`Description`/`OgImageUrl` (validados: textos com teto, OG só http(s)).
- **OG image como URL** (admin cola a URL de um asset/imagem) em vez de upload dedicado — escopo
  enxuto; o admin pode reusar a URL de qualquer imagem já hospedada.
- **API** `SeoController`: `GET /seo/public` (anônimo, p/ storefront), `GET /seo` (admin) e
  `PUT /seo/{pageKey}` (upsert; `PageKey` vem da rota — opcional no corpo p/ não exigir duplicar).
  `GetSeoSettingsQuery` devolve TODAS as páginas do catálogo (vazias quando não editadas).
- **RBAC** `ManageSeo` (só Administrator). Auditoria reusa `SettingsUpdated` + `AuditedEntityType.SeoSetting`.
- **Storefront** usa a **metadata NATIVA do React 19**: componente `PageMeta` renderiza `<title>`/
  `<meta>` (içados para o `<head>` pelo React) com prioridade prop → SEO do admin → defaults
  (nome da loja; na PDP, nome/descrição/imagem do produto). Sem libs (`react-helmet` desnecessário).

**Por quê.** React 19 hoista metadata, então não há dependência extra. Catálogo fechado evita chaves
soltas e dá ao admin um formulário previsível. Default em cascata mantém SEO bom mesmo sem edição.

**Consequências.** Migration `AddSeoSettings` (tabela `SeoSettings`) criada e aplicada. Tela admin
`/seo` (menu "SEO"). Futuro: sitemap.xml/robots dinâmicos, dados estruturados (JSON-LD), upload de OG.

---

## ADR-052 — Newsletter + cupom de boas-vindas

**Contexto.** Faltava captura de leads na vitrine e o incentivo clássico de PME ("ganhe X% na 1ª
compra"), já prometido na faixa de aviso. Precisava ser público, simples e sem duplicar cupons em
reinscrições.

**Decisão.**
- **`NewsletterSubscriber`** (`Store.Domain/Newsletter`): e-mail único (lowercase), `Source`,
  `WelcomeCouponCode`, `CreatedAt`. Índice único no e-mail.
- **`SubscribeNewsletterCommand`** (público): idempotente — reinscrição devolve o MESMO cupom
  (`AlreadySubscribed=true`) sem criar outro. Na 1ª vez, **emite um cupom real** reusando `Coupon`
  (`Percentage` 10%, `MaxUses=1`, validade 30 dias, código único `BEMVINDO####` sem caracteres
  ambíguos) e devolve o código na resposta.
- **API** `POST /api/newsletter` (`[AllowAnonymous]`). Sem RBAC (público).
- **Storefront:** `NewsletterSignup` no rodapé do `StoreShell` — exibe o cupom na hora do sucesso.

**Por quê.** Reusar `Coupon` dá um cupom **de verdade** (validável no checkout) sem subsistema novo.
Idempotência evita enxurrada de cupons e e-mails repetidos. Devolver o código na resposta entrega o
incentivo imediatamente — **e-mail de confirmação fica como follow-up** (evita montar template agora).

**Consequências.** Migration `AddNewsletter` (tabela `NewsletterSubscribers`) criada e aplicada.
Cada inscrição cria uma linha em `Coupons`. Futuro: e-mail de boas-vindas (template + dispatch),
double opt-in, tela admin de inscritos (repo já tem `CountAsync`), integração com provedor de e-mail marketing.

---

## ADR-053 — Avaliações de produto (reviews)

**Contexto.** Faltava prova social: avaliações de clientes com estrelas na PDP e no card, moderação
pelo admin e um ranking dos mais bem avaliados no dashboard.

**Decisão.**
- **`ProductReview`** (`Store.Domain/Reviews`): produto+cliente (índice único — 1 avaliação por par),
  nota 1..5, comentário, **nome do cliente fotografado** (consistência pós-troca/anonimização), resposta
  da loja (`AdminReply`) e flags de moderação `AdminLoved`/`AdminResolved`. **`ProductReviewReaction`**:
  "amei" do cliente (único ReviewId+CustomerId; contagem derivada por consulta, sem denormalizar).
- **Autenticação dupla:** ler é público; **criar/reagir exige cliente logado** (`CustomerOrAdmin` +
  `ICurrentUserService.UserId`); **moderar exige admin** (`ManageReviews`). Criar é upsert (reavaliar
  edita a própria). Reações: cliente só "amei"; admin "amei"/"resolvido" (flags da loja) + responder/excluir.
- **Estrelas no card:** `ProductSummaryDto` ganhou `RatingAverage`/`RatingCount`, preenchidos **em lote**
  no `ProductFavoriteMapper.ToSummariesAsync` (parâmetro opcional `IReviewRepository`) — sem N+1; busca e
  curadoria já mostram estrelas.
- **Dashboard:** card "mais bem avaliados" via **endpoint próprio** (`/admin/reviews/top-rated`), sem
  inchar a query monolítica do dashboard; some quando não há avaliações.
- **RBAC** `ViewReviews`/`ManageReviews` (Administrator + Support — atendimento modera). Auditoria
  `ReviewReplied`/`ReviewModerated`/`ReviewDeleted` + `AuditedEntityType.ProductReview`.

**Por quê.** Snapshot do nome evita inconsistência/LGPD nas listagens. Agregados em lote dão estrelas no
card sem reescrever as queries de produto. Endpoint separado de top-rated mantém o dashboard desacoplado.

**Consequências.** Migration `AddProductReviews` (tabelas `ProductReviews`/`ProductReviewReactions`)
criada e aplicada. `IProductRepository.GetByIdsAsync` (já criado na ADR-050) reusado. `ToSummariesAsync`
ganhou parâmetro opcional — call sites públicos passam o review repo. Futuro: compra verificada,
denúncia/abuso, ordenação por úteis, fotos na avaliação, e-mail pedindo avaliação pós-entrega.

---

## ADR-054 — Integração Melhor Envio (frete)

**Contexto.** O frete era calculado por fórmula interna (`ConfigurableShippingService`) e a etiqueta
por um provider fake. Faltava um provider logístico real (cotação + emissão/cancelamento de etiqueta +
rastreio) plugável sem tocar no domínio, com feature flag para ligar/desligar. Docs em `docs/melhor-envio/`.

**Decisão.**
- **Encaixe nas abstrações existentes:** `IShippingService` (cotação) → `MelhorEnvioShippingService`;
  `IShippingProvider` (etiqueta) → `MelhorEnvioShippingProvider`. Seletores (`ShippingServiceSelector`/
  `ShippingProviderSelector`) escolhem Melhor Envio × interno em runtime pela flag
  **`Shipping.MelhorEnvioEnabled`** (default ON, kill switch); ambos ficam por dentro dos decorators de
  resiliência já existentes (timeout 3s + fallback estimado / pipeline de criação).
- **OAuth conta única:** fluxo authorization_code; `state` anti-CSRF **assinado e stateless** (cifrado
  por `ISecretProtector`, TTL 10min). Access token (~30d)/refresh (~45d) persistidos **cifrados** em
  `MelhorEnvioCredential`; refresh-ahead on-demand + job diário no Worker. Callback anônimo protegido
  pelo state. Endpoints `/api/integrations/melhor-envio` (`authorize-url`/`status`/`disconnect` RBAC,
  `callback` anônimo).
- **Cripto (`Services/Vault`):** o Vault existente é cofre de *alias de cartão*, então novo
  **`ISecretProtector` + `AesGcmSecretProtector`** (AES-256-GCM, chave por env `SecretProtection__Key`,
  fallback dev derivado) — determinístico entre API e Worker (o Data Protection padrão separa keyring
  por app).
- **RBAC** `ViewIntegrations`/`ManageIntegrations` (só Administrator na v1, herança automática).
- **Cotação/etiqueta:** pacote único (dimensões padrão; peso = peso/item × qtd — dims reais por produto
  são melhoria futura); escolhe a opção válida mais barata; etiqueta via cart→checkout→generate; erro
  transitório re-lançado (pipeline re-tenta), recusa definitiva vira dado.
- **Frontend:** Admin — tela Integrações→Melhor Envio (status/conectar/desconectar/ambiente). Storefront —
  `ShippingPreview` exibe transportadora/serviço.

**Por quê.** As duas abstrações de frete já existiam justamente para trocar o provider sem mexer no
domínio. O `state` assinado evita estado de sessão no servidor. AES-GCM keyed por env resolve o
compartilhamento de chave entre API e Worker que o Data Protection padrão não garante. Flag default-ON
degrada para o cálculo interno sem quebrar o checkout.

**Consequências.** Migration `AddMelhorEnvioCredential` criada e aplicada. Cadeia de frete passou de
Singleton→Scoped (caminho ME depende de repo/auth scoped). Segredos por env var; `ClientId`/`ClientSecret`
não commitados. Testes: unit 886 · integração 320 · admin 170 · storefront 237 (todos verdes). Melhorias
futuras (`docs/melhor-envio/MELHORIAS-FUTURAS.md`): multi-conta, dims reais por produto, webhook de status,
múltiplas opções no checkout, homologação com URL fixa, idempotência no carrinho do ME.

---

## Resumo executivo

| # | Decisão | Status |
|---|---|---|
| 001 | Clean Architecture | Aplicada |
| 002 | .NET 8 LTS | Aplicada |
| 003 | PostgreSQL + EF Core Code First | Aplicada |
| 004 | Sem MediatR | Aplicada |
| 005 | Mapster | Aplicada |
| 006 | FluentValidation no handler | Aplicada |
| 007 | NSubstitute | Aplicada |
| 008 | Testcontainers | Aplicada |
| 009 | GUIDs únicos no lugar de Respawn | Aplicada |
| 010 | Migration NÃO no startup | Aplicada |
| 011 | ForwardedHeaders opt-in | Aplicada |
| 012 | Application Insights opt-in | Aplicada |
| 013 | Blob Storage com provider configurável | Aplicada |
| 014 | Key Vault apenas documentado | Documentada |
| 015 | Service Bus deferido | Roadmap |
| 016 | Redis deferido | Roadmap |
| 017 | Value Objects para conceitos importantes | Aplicada |
| 018 | Domínio rico | Aplicada |
| 019 | `coupon/preview` e `shipping/calculate` em Carts | Aplicada |
| 020 | Saved payment methods são aliases/tokenizados simulados para MVP seguro | Decidida (Fase 14) |
| 021 | Resend (provider real) + envio assíncrono Hangfire + auditoria EmailLogs | Aplicada |
| 022 | Templates HTML profissionais white-label (layout mestre + branding por configuração) | Aplicada |
| 023 | Cloudflare R2 atrás de `IFileStorageProvider` (+ WebP/thumb, `ProductImage`) | Aplicada |
| 024 | Wishlist como agregado próprio (índice único) + favorito derivado de ids no front | Aplicada |
| 025 | Carrinho/wishlist anônimos persistentes + merge (união) no login (SyncManager) | Aplicada |
| 026 | Notas fiscais (NF-e) como agregado próprio + status AwaitingInvoice/InvoiceIssued | Aplicada |
| 027 | InventoryReservation (físico/reservado/disponível) + lock pessimista + expiração | Aplicada |
| 028 | Dashboard executivo agregado no backend num único endpoint (`/api/dashboard`) | Aplicada |
| 029 | InventoryMovement como livro-razão imutável do estoque | Aplicada |
| 030 | RBAC do Admin com `AdminUser` separado do `Customer` (1 role por usuário) | Aplicada |
| 031 | Trilha de auditoria `AdminAuditLog` (imutável, explícita) + role `Auditor` (segregação) | Aplicada |
| 032 | Recuperação de carrinho abandonado: `AbandonedCartRecovery` + Worker/Hangfire + token hasheado/expira | Aplicada |
| 033 | Hardening: rate limit, lockout admin, `AdminAccessLog`, anti-timing, headers/CSP/HSTS, CSRF avaliado | Aplicada |
| 034 | Resiliência operacional: pagamento atrasado não reabre pedido; `OrderOperationalIssue` + estorno automático + máquina de estados endurecida | Aplicada |
| 035 | Frete como agregado próprio (`Shipment`) + `IShippingProvider`; criação resiliente (falha não cancela pedido) | Aplicada |
| 036 | Idempotência de eventos externos (`ProcessedExternalEvent`) + webhook de pagamento atrás de feature flag | Aplicada |
| 037 | Pedido como documento histórico: snapshots de produto/preço/cliente/endereço/cupom/frete/pagamento na compra | Aplicada |
| 038 | Delete lógico (soft delete) de Produto/Categoria/Cliente/Cupom + restore; filtro explícito (sem global filter); unicidade parcial; RBAC só Administrator; ≠ anonimização LGPD | Aplicada |
| 039 | Resiliência de integrações externas (Polly v8): timeout/retry/backoff/jitter/circuit breaker por provider; frete 3s + fallback estimado; envio sem fallback falso; pagamento com idempotência + reconciliação (sem fallback); e-mail dedup; storage/CEP resilientes | Aplicada |
| 040 | Idempotência de checkout/pagamento (header `Idempotency-Key` + `IdempotencyRecord`) + guardas de concorrência: índice único de pagamento ativo, dedup de estoque/e-mail, `xmin` token, jobs sem execução concorrente, 409 em violação de unicidade | Aplicada |
| 041 | Central de Alertas Operacionais (`OperationalAlert`): dedup por índice único parcial + reopen com cooldown 120min; detecção via job + espelho 1:1 de `OrderOperationalIssue`; circuito/job-failure em tempo real; Manage só Administrator; card no Dashboard | Aplicada |
| 042 | Reconciliação Financeira / Fechamento (`FinancialReconciliationRun`/`Item`): compara interno × gateway por período; separa bruto/líquido/taxa/estorno/divergência (taxa ≠ erro); provider abstrato + fake (Mercado Pago futuro); divergência crítica → alerta, impacto operacional → issue; RBAC Admin/Financeiro (Auditor sem acesso); job diário desabilitado | Aplicada |
| 043 | Job diário de consistência (`DailyConsistencyCheckJob`): rede de segurança que reexecuta rotinas idempotentes (catch-all configurável) e detecta/escala lacunas; auto-corrige só o seguro, resto vira issue/alerta; nunca cobra/baixa estoque/aprova/cria frete em duplicidade nem reabre pedido cancelado; DryRun + idempotência + batch; sem tabela/endpoint; tipo de alerta `ConsistencyAutoFixFailure` | Aplicada |
| 044 | Proteção contra erro humano: `xmin` em `Product` + `ExpectedCurrentStock` (estoque nunca negativo/sobre dado defasado); ajuste manual com prévia + confirmação de saída grande (≥50% ou zera) + `Idempotency-Key`; cancelamento/estorno admin exigem motivo + digitar número do pedido; preço/cupom sem zero (percentual 1–100); nota obrigatória em alerta crítico; `BusinessRuleException.Code`→`code` no ProblemDetails; `DangerousActionDialog` no Admin; backend é a fonte final | Aplicada |
| 045 | LGPD: `DataPrivacyRequest` (solicitação + aprovação do Admin) + anonimização básica idempotente/transacional (`IsAnonymized`, ≠ soft delete; bloqueia login derivado; mascarra PII, revoga marketing, invalida tokens, remove endereços/carrinho/wishlist); preserva pedidos/pagamentos/snapshots/auditoria; aceite obrigatório de termos/política no cadastro + marketing opt-in; páginas `/privacy` e `/terms` placeholder; RBAC View(Admin+Auditor)/Manage(Admin); migration `AddDataPrivacy` aplicada. Texto jurídico a revisar | Aplicada |
| 046 | Feature Flags / Kill Switch (`FeatureFlag` persistida + catálogo + cache TTL + default seguro): liga/desliga comportamentos em runtime sem deploy. 3 integrados (pagamento `CreatePaymentCommand`; cotação de frete `ResilientShippingService`; envio automático `PaymentApprovalService` + Worker), demais seedadas/preparadas. Kill switch ≠ erro técnico (sem retry/spam; alerta `FeatureFlagDisabled` em crítica, auto-resolve ao religar). Tela Admin + bloco `operational` público (só flags públicas); RBAC View(Admin+Auditor)/Manage(Admin); auditoria `FeatureFlagChanged`. Webhook fora da v1. Migration `AddFeatureFlags` aplicada | Aplicada |
| 047 | Exportação de dados no Admin (CSV/XLSX) síncrona: Pedidos/Clientes/Produtos com filtros das listagens, projeção AsNoTracking + lookups em lote + `Take(max+1)`, limites (10k/10k/20k) e **período obrigatório em pedidos**; CSV próprio (UTF-8+BOM/`;`/escape) + XLSX via ClosedXML; RBAC dedicado `Export*` (Auditor não exporta); LGPD (cliente anonimizado mascarado inclusive em pedidos; CPF só Administrator; sem cartão/tokens); auditoria `DataExported`; `FileContentResult`. Sem migration (usa AdminAuditLog). Assíncrono/itens-por-linha fora da v1 | Aplicada |
| 049 | Logs estruturados (JSONL) com correlação cruzada: Serilog + `Serilog.Sinks.File` + `CompactJsonFormatter`; arquivo por processo (`backend-*.jsonl`/`worker-*.jsonl`) com rotação diária/retenção 14/teto 100MB (config `LoggingFiles`); `ICorrelationContext` (AsyncLocal) + `CorrelationIdMiddleware` (valida/reutiliza/gera `X-Correlation-Id`, devolve no header) + `CorrelationJobFilter` (correlationId/JobName/JobRunId + job.started/completed/failed por job); `correlationId` no ProblemDetails → "Código de suporte" na Store/Admin; `LogFields`/`LogEvents`/`ILogger.LogEvent`; sanitização (`SensitiveDataDestructuringPolicy` + `LogSanitizer`); 1ª leva instrumenta checkout/pagamento/webhook/frete/estoque/jobs; sem migration. 2ª leva: e-mail/LGPD/flags/issues-alerts | Aplicada |
| 048 | Validação de regras e prontidão de venda da V1: feature flags **efetivas vs. planejadas** (`IsImplemented`; Admin mostra "Planejada" e bloqueia alterar — `feature_not_implemented`); tornadas efetivas `Store.Checkout/Cart/Maintenance` (barreira em checkout/carrinho + UX no storefront) e os 5 jobs (skip por flag); janela de cancelamento do cliente (só antes de `Shipped`; 409 `order_already_shipped`, admin mantém regra própria); `Order.UpdatedAt` (migration `AddOrderUpdatedAt`); docs `business-rules.md`/`e2e-flows.md`/`testing/e2e-plan.md`. Webhook de pagamento real e export LGPD do titular ficam no roadmap | Aplicada |
