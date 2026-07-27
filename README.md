# 🛒 Clean Architecture E-commerce API

> Backend profissional de e-commerce em **.NET 8** com **Clean Architecture**, domínio rico, **PostgreSQL**, **Docker**, testes automatizados e preparação para **Azure**.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791?logo=postgresql&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-8-512BD4)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Tests](https://img.shields.io/badge/tests-1210%20passing-brightgreen)
![Build](https://img.shields.io/badge/build-passing-brightgreen)
![License](https://img.shields.io/badge/license-MIT-blue)

> **Frontend em repositório separado:** **[GustavoCriado01/ecommerce-frontend](https://github.com/GustavoCriado01/ecommerce-frontend)**
> (Storefront + Admin em React/TypeScript/Vite). Este repositório contém **apenas o backend
> (.NET 8 + Worker)**. Os dois conversam via API REST (`X-Correlation-Id` ponta a ponta).

> ⚠️ **Status: projeto descontinuado (2026), mantido como portfólio.** O encerramento foi uma
> **decisão de negócio** após leitura de mercado — não limitação técnica: no fim o backend estava
> com build limpo e **1210 testes verdes**. O racional completo está em
> [`PROJECT-CLOSED.md`](PROJECT-CLOSED.md).

---

## ✨ Em uma linha

API REST de e-commerce construída em camadas (Domain / Application / Infrastructure / Api), com regras de negócio dentro do domínio (não em serviços anêmicos), banco PostgreSQL via EF Core (code-first), dezenas de endpoints documentados em Swagger, JWT, **1210 testes verdes** e pacote pronto para deploy em Azure App Service / Container Apps.

---

## 📸 Swagger / OpenAPI

![Swagger UI da Store API](docs/screenshots/01-swagger.png)

> Documentação interativa (OAS 3.0) com botão **Authorize** (JWT) e cadeado por endpoint protegido, servida em `/swagger` no ambiente de Development.

---

## 🚀 Funcionalidades

- 📦 **Catálogo** — categorias e produtos (CRUD admin, busca textual, gestão de estoque, múltiplas imagens por produto com imagem principal).
- 👤 **Clientes** — cadastro público, múltiplos endereços, consulta de CEP via ViaCep.
- 🛍️ **Carrinho** — adicionar/remover/limpar itens, recálculo automático, preview de cupom e frete.
- ❤️ **Favoritos (wishlist)** — toggle por produto (idempotente, sem duplicar), listagem paginada "mais recentes primeiro", `isFavorite` nas listagens de produto (sem N+1). Endpoints em `/api/wishlist`.
- 🔄 **Carrinho + wishlist anônimos e persistentes** — funcionam deslogado (localStorage), e no **login** fazem UNIÃO com a conta sem perder/duplicar (`/api/wishlist/merge`, `/api/carts/sync`); preparado para múltiplos dispositivos. Ver ADR-025.
- 🧾 **Notas Fiscais (NF-e)** — CRUD manual no admin com upload de PDF/XML (R2), 1 nota por pedido, status `AwaitingInvoice`/`InvoiceIssued`, timeline + e-mails ao cliente, leitura da própria nota pelo cliente. Endpoints em `/api/invoices`. Ver ADR-026.
- 📦 **Reserva de estoque concorrente** — separa físico/reservado/disponível (`InventoryReservation`): reserva no fechamento do pedido (lock pessimista `SELECT FOR UPDATE`), consumo no pagamento, liberação na recusa/cancelamento, expiração via Hangfire. Resolve o "último item" sem oversell. Ver [docs/INVENTORY.md](docs/INVENTORY.md) e ADR-027.
- 📊 **Dashboard executivo** — `GET /api/dashboard` agrega tudo no banco (receita/ticket/clientes com comparativo, receita por dia/mês, pedidos por status, top produtos/categorias/clientes, pagamentos, estoque, cupons). Admin com filtro de período, gráficos e auto-refresh. Ver [docs/DASHBOARD.md](docs/DASHBOARD.md) e ADR-028.
- 📒 **Movimentações de estoque (livro-razão imutável)** — `InventoryMovement` audita toda entrada/saída/reserva/ajuste com saldos físico/reservado/disponível antes e depois. Endpoints `/api/inventory-movements` (+por produto); ajuste manual exige motivo. Ver [docs/INVENTORY-MOVEMENTS.md](docs/INVENTORY-MOVEMENTS.md) e ADR-029.
- 💳 **Pedidos** — criação a partir do carrinho, transição de status (`Pending → Paid → Shipped → Delivered`), cancelamento, snapshot do produto no momento do pedido.
- 💰 **Pagamentos** — gateway fake configurável (`AlwaysApprove` / `AlwaysRefuse` / `Random`); aprovação dispara `OrderPaidDomainEvent` automaticamente.
- 🎟️ **Cupons** — desconto fixo/percentual, validação de expiração, sem total negativo.
- 🔐 **Autenticação JWT** (HS256) com policies `AdminOnly` / `CustomerOrAdmin` e proteção anti-IDOR.
- 📤 **Storage** plugável (`IFileStorageProvider`): filesystem local (dev), **Cloudflare R2** (prod) ou Azure Blob; imagens otimizadas p/ WebP + thumbnail. Ver [docs/STORAGE.md](docs/STORAGE.md).
- 🎨 **Identidade visual** white-label: nome, cores e **logo + banner da home** (upload na tela de Identidade da Loja, via R2) — aplicada ao storefront e aos e-mails.
- 🩺 **Health checks** cloud-ready (`/health`, `/health/ready`, `/health/live`) com Postgres + storage.
- 📊 **Observabilidade** — Serilog + CorrelationId middleware, Application Insights opt-in.
- 🔔 **Central de Alertas Operacionais** — visão acionável e deduplicada do que precisa de atenção (pedidos travados, integrações falhando, estoque baixo, jobs com erro, problemas operacionais espelhados) sem ler logs nem o dashboard do Hangfire; detecção via Worker + reopen com cooldown; ações acknowledge/resolve/ignore (só Administrator) auditadas; card no Dashboard. Endpoints em `/api/admin/operational-alerts`. Ver [docs/operations.md](docs/operations.md) e ADR-041.
- ⚖️ **Reconciliação Financeira / Fechamento** — área Financeiro que compara o que a loja registrou com o que o gateway confirmou/liquidou por período, separando **bruto, líquido, taxa, estorno e divergência real** (taxa não é erro); classifica divergências (faltante, valor, status, chargeback, duplicidade…), gera alerta/issue quando crítico, com provider abstrato (`Fake` na v1, Mercado Pago futuro) e job diário opcional. Endpoints em `/api/admin/financial-reconciliation`. Ver [docs/payment.md](docs/payment.md) e ADR-042.
- 🩹 **Saneamento diário de inconsistências** — `DailyConsistencyCheckJob`: rede de segurança que reexecuta rotinas idempotentes (catch-all) e **detecta/escala** o que escapou dos jobs rápidos (reserva órfã, pedido terminal com pagamento aprovado, pagamento duplicado, frete/estorno presos, movimento de estoque ausente). Auto-corrige **só o seguro**; o resto vira issue/alerta — nunca cobra/baixa estoque/aprova/cria frete em duplicidade nem reabre pedido cancelado. Suporta DryRun. Ver [docs/operations.md](docs/operations.md) e ADR-043.
- 🛡️ **Proteção contra erro humano** — ações sensíveis (ajuste de estoque, cancelamento, estorno, alerta crítico) com confirmação reforçada (digitar o número do pedido), motivo obrigatório, prévia/limites de estoque (`xmin` + saída grande), preço/cupom sem zero e mensagens claras (`code` no ProblemDetails); backend é a fonte final. Ver [docs/decisions.md](docs/decisions.md) e ADR-044.
- 🔒 **LGPD / Privacidade** — aceite de Termos/Política no cadastro, consentimento de marketing opt-in reversível, e **exclusão de conta** com aprovação do Admin → **anonimização básica** idempotente (mascarra PII, revoga marketing, invalida sessões/tokens, remove endereços/carrinho/wishlist) **preservando** pedidos/pagamentos/auditoria. Tela Admin **Privacidade / LGPD** e área **Privacidade e dados** do cliente. Ver [docs/privacy.md](docs/privacy.md) e ADR-045.
- 🎚️ **Feature Flags / Kill Switch operacional** — liga/desliga comportamentos críticos (pagamento, cotação de frete, criação automática de envio, **checkout/carrinho/manutenção da loja**, jobs) em runtime pelo Admin, sem deploy. Flags persistidas + catálogo + cache + default seguro; críticas exigem motivo e geram alerta ao desligar; Store recebe só flags públicas. Backend é a barreira (409 `feature_disabled`). Flags ainda **planejadas** aparecem como "Planejada" e não podem ser alteradas (nada de botão que não faz nada). Ver [docs/feature-flags.md](docs/feature-flags.md) e ADR-046/048.
- 📤 **Exportação de dados no Admin (CSV/XLSX)** — Pedidos/Clientes/Produtos respeitando filtros, RBAC dedicado (`Export*`), LGPD (cliente anonimizado mascarado, CPF só Administrator) e limites; tudo auditado. Ver [docs/exports.md](docs/exports.md) e ADR-047.
- 📋 **Regras de negócio e fluxos documentados** — documento central de regras ([docs/business-rules.md](docs/business-rules.md)), mapa de fluxos ponta a ponta ([docs/e2e-flows.md](docs/e2e-flows.md)) e plano de testes E2E ([docs/testing/e2e-plan.md](docs/testing/e2e-plan.md)); janela de cancelamento do cliente (só antes do envio) e `Order.UpdatedAt`. Ver ADR-048.
- 🔎 **Logs estruturados com correlação cruzada** — JSONL (Serilog + `CompactJsonFormatter`) em arquivo por processo (`logs/backend-*.jsonl`/`logs/worker-*.jsonl`), com `correlationId` atravessando request HTTP → handler → providers → Worker/jobs. Abra um pedido e ache nos logs todo o rastro (checkout, pagamento, webhook, estoque, frete, jobs). `correlationId` no `ProblemDetails` vira **"Código de suporte"** na Store/Admin. Sanitização de PII/segredos. Ver [docs/observability.md](docs/observability.md) e ADR-049.
- 📄 **Swagger/OpenAPI** com botão Authorize e cadeado por endpoint protegido.

---

## 🧱 Stack

| Camada | Tecnologia |
|---|---|
| Runtime | .NET 8 (LTS) |
| Web | ASP.NET Core (Minimal Hosting + Controllers) |
| Persistência | EF Core 8 + Npgsql 8 (PostgreSQL 16, code-first) |
| Mapeamento | Mapster |
| Validação | FluentValidation |
| Logging | Serilog + `Enrich.FromLogContext` |
| Auth | JWT Bearer (HS256) com `JwtSecurityTokenHandler` |
| Storage | Cloudflare R2 (`AWSSDK.S3`), Azure Blob ou filesystem local; otimização `SixLabors.ImageSharp` |
| Telemetria | Application Insights (opt-in) |
| Testes | xUnit, NSubstitute, FluentAssertions |
| Integração | Testcontainers (Postgres real) + `WebApplicationFactory` |
| Container | Docker (multi-stage) + Docker Compose |

Justificativas (sem MediatR, sem Moq, GUIDs únicos no lugar de Respawn, migration fora do startup, etc.) em [docs/decisions.md](docs/decisions.md).

---

## 🏛️ Arquitetura

**Clean Architecture** — dependências apontam sempre para dentro:

```
┌──────────────────────────────────────────────────────────────┐
│  Store.Api (controllers, auth, exception handler, middleware)│
└─────────────────────┬────────────────────────────────────────┘
                      ▼
┌──────────────────────────────────────────────────────────────┐
│  Store.Application (commands, queries, handlers, validators) │
└────────────┬────────────────────────────┬────────────────────┘
             ▼                            ▼
┌──────────────────────────┐   ┌──────────────────────────────┐
│  Store.Domain            │   │  Store.Infrastructure         │
│  - Entidades + agregados │   │  - EF Core + StoreDbContext   │
│  - Value Objects         │   │  - Configurations             │
│  - Domain Events         │   │  - Repositórios + UoW         │
│  - Exceptions tipadas    │   │  - ViaCep, Storage, Payment   │
│  - Sem deps externas     │   └──────────────────────────────┘
└──────────────────────────┘
```

- **`Store.Domain`** — sem dependências externas. Agregados raiz (Product, Category, Customer, Cart, Order, Payment, Coupon), Value Objects (`Money`, `Email`, `Sku`, `Address`), domain events e exceptions tipadas.
- **`Store.Application`** — commands/queries/handlers/validators. Declara interfaces de repositório/serviço externo.
- **`Store.Infrastructure`** — EF Core, repositórios, UnitOfWork, adapters de ViaCep/Storage/Payment.
- **`Store.Api`** — entry-point HTTP, JWT, Swagger, ProblemDetails RFC 7807, CorrelationId middleware.

Detalhes em [docs/architecture.md](docs/architecture.md).

---

## 📁 Estrutura

```
.
├── src/
│   ├── Store.Domain/              # Entidades, VOs, eventos, exceptions
│   ├── Store.Application/         # Commands, queries, handlers, validators
│   ├── Store.Infrastructure/      # EF Core, repos, UoW, ViaCep, Storage, E-mail (Resend/Fake)
│   ├── Store.Api/                 # Controllers, Auth, Middleware, Program.cs
│   └── Store.Worker/              # Hangfire: jobs diários + fila "emails"
├── tests/
│   ├── Store.UnitTests/           # 889 testes (Domain + Application)
│   └── Store.IntegrationTests/    # 321 testes (API + DB via Testcontainers)
├── docs/
│   ├── architecture.md            # Camadas, agregados, fluxo de request
│   ├── api.md                     # 33 endpoints + ProblemDetails
│   ├── authentication.md          # JWT, policies, anti-IDOR
│   ├── database.md                # Schema, índices, migrations
│   ├── testing.md                 # Estratégia, Testcontainers, helpers
│   ├── cloud-azure.md             # App Service, Container Apps, Blob, AppInsights
│   ├── STORAGE.md                 # Object storage: Cloudflare R2 / Local / Azure Blob
│   ├── EMAILS.md                  # E-mail assíncrono: Resend, Hangfire, EmailLogs
│   └── decisions.md               # ADRs consolidados (inclui ADR-021 e-mail)
├── docker-compose.yml             # postgres + api + azurite (profile)
├── Dockerfile                     # build multi-stage, runtime aspnet:8.0
├── Store.sln
└── .env.example                   # modelo de variáveis de ambiente
```

---

## ⚡ Quick start (local)

Requisitos: **.NET 8 SDK** e **Docker**.

```bash
# 1. Subir Postgres local (porta 5432)
docker compose up -d postgres

# 2. Aplicar migrations
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api

# 3. Subir a API em Development
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/Store.Api
```

Swagger em [http://localhost:5295/swagger](http://localhost:5295/swagger). Health em `/health`, `/health/ready`, `/health/live`.

> 💡 **Dados de demonstração (dev):** com a API no ar, rode `python scripts/seed_demo.py`
> (ajuste `BASE_URL` conforme a porta) para popular catálogo, clientes e pedidos pagos —
> o suficiente para o Dashboard do admin exibir indicadores. Veja o cabeçalho do script.

Para obter um token mock (apenas Development):

```bash
curl -X POST http://localhost:5295/api/auth/dev-token \
  -H "Content-Type: application/json" \
  -d '{"customerId":"11111111-1111-1111-1111-111111111111","email":"admin@store.com","role":"Admin"}'
```

---

## 🐳 Rodar tudo com Docker

```bash
docker compose up -d
curl http://localhost:8080/health
```

Sobe **postgres + api** prontos para uso. Para incluir o Azurite (Azure Blob emulator):

```bash
docker compose --profile azurite up -d
```

---

## 🗃️ Migrations

```bash
# Criar nova migration
dotnet ef migrations add <Nome> -p src/Store.Infrastructure -s src/Store.Api

# Aplicar no banco
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api

# Gerar script SQL idempotente (CI/CD)
dotnet ef migrations script --idempotent \
  -p src/Store.Infrastructure -s src/Store.Api -o migrations.sql
```

> ⚠️ **Em produção, a migration NÃO roda no startup** (risco em scale-out). Rodar manualmente ou via pipeline antes do rollout. Detalhes em [docs/database.md](docs/database.md).

---

## 🧪 Testes

```bash
# Unitários — Domain + Application (não precisa de Docker)
dotnet test tests/Store.UnitTests/Store.UnitTests.csproj --nologo

# Integração — sobe postgres:16-alpine via Testcontainers (precisa de Docker)
dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj --nologo

# Tudo
dotnet test Store.sln --nologo
```

### Status atual

| Suite | Quantidade | Tempo |
|---|---|---|
| 🧪 Unitários (Domain + Application) | **889** ✅ | ~2 s |
| 🔌 Integração (API + DB) | **321** ✅ | ~1 min |
| **Total backend** | **1210 verdes** | |

Frontend: **237** (storefront) + **170** (admin) testes verdes.

Cobertura, helpers (`PostgresFixture`, `CustomWebApplicationFactory`, `AuthTokenHelper`, `IntegrationTestBase`) e estratégia de testes em [docs/testing.md](docs/testing.md).

---

## ☁️ Azure (preparado, sem deploy real)

A aplicação está pronta para rodar em **Azure App Service for Linux Container** ou **Azure Container Apps**, com:

- **Azure Database for PostgreSQL** (`SslMode=Require` documentado).
- **Cloudflare R2** (default de prod) ou **Azure Blob** via provider switch (`Storage:Provider`). Ver [docs/STORAGE.md](docs/STORAGE.md).
- **Application Insights** opt-in (`APPLICATIONINSIGHTS_CONNECTION_STRING`).
- **ForwardedHeaders** opt-in para proxy/Front Door.
- **Azurite** local para testar Blob sem custo.
- **Health checks** mapeados para liveness/readiness/startup por plataforma.

Service Bus, Redis e Key Vault são tratados como roadmap em [docs/cloud-azure.md](docs/cloud-azure.md) (decisões em [docs/decisions.md](docs/decisions.md)).

---

## 📚 Documentação adicional

| Tema | Arquivo |
|---|---|
| Arquitetura (camadas, agregados, fluxo) | [docs/architecture.md](docs/architecture.md) |
| API REST (33 endpoints, ProblemDetails) | [docs/api.md](docs/api.md) |
| Autenticação (JWT, policies, anti-IDOR) | [docs/authentication.md](docs/authentication.md) |
| Banco de dados (schema, migrations, VOs) | [docs/database.md](docs/database.md) |
| Testes (pirâmide, Testcontainers, helpers) | [docs/testing.md](docs/testing.md) |
| Cloud / Azure (env vars, App Service, Container Apps) | [docs/cloud-azure.md](docs/cloud-azure.md) |
| E-mail (Resend, Hangfire, EmailLogs, templates HTML white-label) | [docs/EMAILS.md](docs/EMAILS.md) |
| Decisões técnicas (ADRs consolidados) | [docs/decisions.md](docs/decisions.md) |

---

## 🔐 Segredos e variáveis de ambiente

> ⚠️ **Nenhum segredo real está versionado neste repositório.**

Toda configuração sensível vem de variáveis de ambiente. Use [`.env.example`](.env.example) como modelo. Em produção, plugar [Azure Key Vault](docs/cloud-azure.md#6-key-vault) nas chaves abaixo:

- `ConnectionStrings__DefaultConnection`
- `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`
- `Storage__AzureConnectionString`
- `ApplicationInsights__ConnectionString`
- `Email__Resend__ApiKey` — chave do Resend; **só** por env/secret, nunca versionada (ver [docs/EMAILS.md](docs/EMAILS.md))
- `Branding__*` — identidade visual **white-label** dos e-mails (nome, logo, cores, suporte, site); default por ambiente, sobreposto pela tela *Identidade da loja* do admin (`GET/PUT /api/store-settings`). Tudo opcional, com defaults neutros (ver [docs/EMAILS.md](docs/EMAILS.md#marca-dos-e-mails--white-label-seção-branding))
- `Hangfire__Dashboard__Username` / `Hangfire__Dashboard__Password` — protegem o dashboard do Worker em produção

Os `appsettings.Development.json` contêm apenas valores **dev-only** (senha `store`, JWT key prefixada `dev-only-secret-...`). Os arquivos `appsettings.json` e `appsettings.Production.json` deixam todos os secrets vazios.

---

## 🛣️ Próximos passos opcionais

Nenhum desses bloqueia o uso do projeto — são evoluções pós-portfólio:

- 🤖 **CI/CD** — GitHub Actions com `dotnet restore + build + test` em PR/main; pipeline de migration como gate no CD.
- 🏗️ **IaC** — Bicep ou Terraform mínimo (App Service + Postgres + Storage + Key Vault + App Insights).
- 🔑 **Auth real** — `/api/auth/login` com password hashing, refresh tokens, integração Entra ID / Auth0 / IdentityServer.
- 🚌 **Service Bus** — publicar Domain Events como Integration Events (`OrderCreated`, `PaymentApproved`, `StockChanged`).
- 🚀 **Cache (Redis)** — leitura de Categorias / Produto por ID.
- 🧬 **Mutation testing** com Stryker.NET.
- 📈 **Testes de carga** com k6 ou NBomber.
- 🎯 **Idempotência** em `POST` (header `Idempotency-Key`).

---

## 📜 Licença

Licenciado sob a **[Licença MIT](LICENSE)** — livre para estudar, usar e adaptar, com atribuição.

---

<p align="center">
  Construído com .NET 8, café e Clean Architecture.
</p>
