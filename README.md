# 🛒 Clean Architecture E-commerce API

> Backend profissional de e-commerce em **.NET 8** com **Clean Architecture**, domínio rico, **PostgreSQL**, **Docker**, testes automatizados e preparação para **Azure**.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791?logo=postgresql&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-8-512BD4)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Tests](https://img.shields.io/badge/tests-310%20passing-brightgreen)
![Build](https://img.shields.io/badge/build-passing-brightgreen)
![License](https://img.shields.io/badge/license-portfolio-lightgrey)

---

## ✨ Em uma linha

API REST de e-commerce construída em camadas (Domain / Application / Infrastructure / Api), com regras de negócio dentro do domínio (não em serviços anêmicos), banco PostgreSQL via EF Core (code-first), 33 endpoints documentados em Swagger, JWT, **310 testes verdes** e pacote pronto para deploy em Azure App Service / Container Apps.

---

## 🚀 Funcionalidades

- 📦 **Catálogo** — categorias e produtos (CRUD admin, busca textual, gestão de estoque, upload de imagem).
- 👤 **Clientes** — cadastro público, múltiplos endereços, consulta de CEP via ViaCep.
- 🛍️ **Carrinho** — adicionar/remover/limpar itens, recálculo automático, preview de cupom e frete.
- 💳 **Pedidos** — criação a partir do carrinho, transição de status (`Pending → Paid → Shipped → Delivered`), cancelamento, snapshot do produto no momento do pedido.
- 💰 **Pagamentos** — gateway fake configurável (`AlwaysApprove` / `AlwaysRefuse` / `Random`); aprovação dispara `OrderPaidDomainEvent` automaticamente.
- 🎟️ **Cupons** — desconto fixo/percentual, validação de expiração, sem total negativo.
- 🔐 **Autenticação JWT** (HS256) com policies `AdminOnly` / `CustomerOrAdmin` e proteção anti-IDOR.
- 📤 **Storage** plugável: filesystem local ou Azure Blob (com Azurite para dev).
- 🩺 **Health checks** cloud-ready (`/health`, `/health/ready`, `/health/live`) com Postgres + storage.
- 📊 **Observabilidade** — Serilog + CorrelationId middleware, Application Insights opt-in.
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
| Storage | `Azure.Storage.Blobs` ou filesystem local |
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
│   ├── Store.Infrastructure/      # EF Core, repos, UoW, ViaCep, Storage
│   └── Store.Api/                 # Controllers, Auth, Middleware, Program.cs
├── tests/
│   ├── Store.UnitTests/           # 244 testes (Domain + Application)
│   └── Store.IntegrationTests/    # 66 testes (API + DB via Testcontainers)
├── docs/
│   ├── architecture.md            # Camadas, agregados, fluxo de request
│   ├── api.md                     # 33 endpoints + ProblemDetails
│   ├── authentication.md          # JWT, policies, anti-IDOR
│   ├── database.md                # Schema, índices, migrations
│   ├── testing.md                 # Estratégia, Testcontainers, helpers
│   ├── cloud-azure.md             # App Service, Container Apps, Blob, AppInsights
│   └── decisions.md               # 19 ADRs consolidados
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
| 🧪 Unitários (Domain + Application) | **244** ✅ | ~260 ms |
| 🔌 Integração (API + DB) | **66** ✅ | ~6 s |
| **Total** | **310 verdes** | |

Cobertura, helpers (`PostgresFixture`, `CustomWebApplicationFactory`, `AuthTokenHelper`, `IntegrationTestBase`) e estratégia de testes em [docs/testing.md](docs/testing.md).

---

## ☁️ Azure (preparado, sem deploy real)

A aplicação está pronta para rodar em **Azure App Service for Linux Container** ou **Azure Container Apps**, com:

- **Azure Database for PostgreSQL** (`SslMode=Require` documentado).
- **Azure Blob Storage** via provider switch (`Storage:Provider=AzureBlob`).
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
| Decisões técnicas (19 ADRs consolidados) | [docs/decisions.md](docs/decisions.md) |

---

## 🔐 Segredos e variáveis de ambiente

> ⚠️ **Nenhum segredo real está versionado neste repositório.**

Toda configuração sensível vem de variáveis de ambiente. Use [`.env.example`](.env.example) como modelo. Em produção, plugar [Azure Key Vault](docs/cloud-azure.md#6-key-vault) nas chaves abaixo:

- `ConnectionStrings__DefaultConnection`
- `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`
- `Storage__AzureConnectionString`
- `ApplicationInsights__ConnectionString`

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

Projeto pessoal / portfólio. Sem licença formal — entre em contato antes de reutilizar comercialmente.

---

<p align="center">
  Construído com .NET 8, café e Clean Architecture.
</p>
