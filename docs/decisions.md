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
