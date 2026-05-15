# Checklist Geral do Projeto

Use este arquivo para marcar o progresso geral.

Legenda:

- [ ] Pendente
- [x] Concluído
- [~] Parcial
- [!] Bloqueado

---

## Fase 1 — Base do Projeto

- [x] Criar solution .NET
- [x] Criar projetos src/Store.Api
- [x] Criar src/Store.Application
- [x] Criar src/Store.Domain
- [x] Criar src/Store.Infrastructure
- [x] Criar tests/Store.UnitTests
- [x] Criar tests/Store.IntegrationTests
- [x] Configurar referências entre projetos
- [x] Configurar Dockerfile
- [x] Configurar docker-compose.yml
- [x] Configurar PostgreSQL no Docker Compose
- [x] Configurar EF Core
- [x] Configurar DbContext
- [x] Configurar Swagger
- [x] Configurar Health Checks
- [x] Rodar dotnet build

---

## Fase 2 — Domínio Rico

- [x] Criar base Entity/AggregateRoot
- [x] Criar Value Object Money
- [x] Criar Value Object Email
- [x] Criar Value Object Address
- [x] Criar entidade Product
- [x] Criar entidade Category
- [x] Criar entidade Customer
- [x] Criar entidade Cart
- [x] Criar entidade Order
- [x] Criar entidade Payment
- [x] Criar entidade Coupon
- [x] Criar regras de estoque
- [x] Criar regras de preço
- [x] Criar regras de carrinho
- [x] Criar regras de pedido
- [x] Criar regras de cupom
- [x] Criar exceptions de domínio
- [x] Criar domain events principais
- [x] Criar testes unitários do domínio

---

## Fase 3 — Application

> Status global: **CONCLUÍDA** — esqueleto, mapeamentos, todos os commands/queries/handlers/validators e DI registry. Build verde, 141 testes verdes.

- [x] Criar DTOs (saída por agregado; entrada via record dos próprios commands)
- [x] Criar Commands (Categoria, Produto, Cliente, Carrinho, Pedido, Pagamento)
- [x] Criar Queries (idem)
- [x] Criar Validators com FluentValidation (1 por command/query, chamado dentro do handler)
- [x] Criar interfaces de repositório (Product, Category, Customer, Cart, Order, Payment, Coupon, UnitOfWork)
- [x] Criar interfaces de serviços externos (CurrentUser, DateTime, FileStorage, PaymentGateway, Shipping, ZipCode)
- [x] Criar use cases/handlers de Produto (9 — Create, Update, Activate, Deactivate, UpdateStock, UploadImage, GetById, List, Search)
- [x] Criar use cases/handlers de Categoria (6 — Create, Update, Activate, Deactivate, GetBySlug, List)
- [x] Criar use cases/handlers de Cliente (6 — Create, Update, AddAddress, SetMainAddress, GetById, FindByZip)
- [x] Criar use cases/handlers de Carrinho (6 — Create, AddItem, UpdateQty, RemoveItem, Clear, Get)
- [x] Criar use cases/handlers de Pedido (7 — CreateFromCart, ChangeStatus, Cancel, ApplyCouponPreview, GetById, ListByCustomer, CalculateShipping)
- [x] Criar use cases/handlers de Pagamento (4 — Create, SimulateApproval, SimulateRefusal, GetById)
- [x] Criar mapeamentos (Cart, Category, Customer, Order, Payment, Product)
- [N/A] Criar pipeline de validação, se usar MediatR (decisão: SEM MediatR; validator chamado no handler)
- [x] Implementar `AddApplication` (validators + Mapster + handlers via reflexão)

---

## Fase 4 — Infrastructure

> Status global: **CONCLUÍDA E VALIDADA EM RUNTIME (2026-05-10)** — DbContext, configurations, repositórios, UoW, serviços externos (ViaCEP, Shipping, Payment fake, Storage local + Azure), Options Pattern, health check de storage. Migration `InitialCreate` **aplicada** num Postgres real (10 tabelas + 14 índices criados). Build verde, 141 testes verdes.

- [x] Implementar DbContext (DbSets dos 7 agregados raiz)
- [x] Implementar EntityTypeConfigurations (7 — Product, Category, Customer, Cart, Order, Payment, Coupon)
- [x] Implementar migrations (InitialCreate gerada e **APLICADA** em 2026-05-10 — 10 tabelas + 14 índices custom + `__EFMigrationsHistory`)
- [x] Implementar repositórios (7 — Product, Category, Customer, Cart, Order, Payment, Coupon)
- [x] Implementar Unit of Work (justificado: mantém Application desacoplada do DbContext)
- [x] Implementar ViaCEP adapter (HttpClientFactory, timeout, tratamento de erro/404, resposta interna)
- [x] Implementar ShippingService fake/configurável (BaseCost + PerItem; frete grátis por **quantidade**)
- [x] Implementar PaymentGateway fake (modos AlwaysApprove/AlwaysRefuse/Random)
- [x] Implementar FileStorageService local (path traversal protegido)
- [x] Implementar AzureBlobStorageService (registrado quando Storage:Provider=AzureBlob)
- [x] Configurar Serilog (já estava ok da Fase 1; nada a alterar)
- [x] Configurar Options Pattern (ViaCepOptions, ShippingOptions, PaymentGatewayOptions, StorageOptions)

---

## Fase 5 — API

> Status global: **CONCLUÍDA E VALIDADA EM RUNTIME (2026-05-10)** — 7 controllers REST + DevAuthController + GlobalExceptionHandler + JWT/Auth/Authorization + Swagger Bearer + CORS configurável + ProblemDetails padronizado. Build verde, 141 testes verdes, API smoke-tested em runtime contra Postgres real (33 paths no Swagger).

- [x] Criar controllers/endpoints de Produtos (9 endpoints — POST/PUT/PATCH activate/deactivate/stock + POST images + GET id/list/search)
- [x] Criar controllers/endpoints de Categorias (6 endpoints)
- [x] Criar controllers/endpoints de Clientes (5 + nested orders + AddressesController para zipcode)
- [x] Criar controllers/endpoints de Carrinho (8 — inclui coupon/preview e shipping/calculate em Carts; ver decisão técnica abaixo)
- [x] Criar controllers/endpoints de Pedidos (4 — POST/GET/PATCH status/PATCH cancel)
- [x] Criar controllers/endpoints de Pagamentos (4 — POST/simulate-approval/simulate-refusal/GET)
- [x] Configurar JWT (HS256, JwtSettings via Options Pattern)
- [x] Configurar autorização por perfil (policies AdminOnly e CustomerOrAdmin; checks de owner via ICurrentUserService)
- [x] Configurar tratamento global de exceções (IExceptionHandler + ProblemDetails RFC 7807; mapeia ValidationException/NotFound/Domain → 400/404/409)
- [x] Configurar Swagger com JWT (botão Authorize + lock por endpoint protegido)
- [x] Configurar CORS (CorsSettings.AllowedOrigins; default vazio em prod = failure-safe)
- [x] Configurar paginação e filtros (queries paginadas via PaginationRequest da Application; query params page/pageSize)

---

## Fase 6 — Testes

> Status global: **CONCLUÍDA E REVALIDADA (2026-05-12)** — Bloco A (validators + handlers), Bloco B1 (infra + health + auth + migration smoke) e Bloco B2 (endpoints por agregado + fluxo completo) verdes. Build: 0 erros, 0 avisos. Testes: **244 unit tests verdes** (231 ms) + **66 integration tests verdes** (5 s).

- [x] Testes unitários de Product (Domain — já existiam da Fase 2)
- [x] Testes unitários de Category (Domain — já existiam da Fase 2)
- [x] Testes unitários de Customer (Domain — já existiam da Fase 2)
- [x] Testes unitários de Cart (Domain — já existiam da Fase 2)
- [x] Testes unitários de Order (Domain — já existiam da Fase 2)
- [x] Testes unitários de Coupon (Domain — já existiam da Fase 2)
- [x] Testes unitários de validators (Application — Fase 6 Bloco A)
- [x] Testes unitários de use cases (Application handlers — Fase 6 Bloco A)
- [x] Testes de integração com PostgreSQL via Testcontainers (Bloco B1 + B2)
- [x] Testes de endpoints principais (B2 — Categories/Products/Customers/Carts/Orders/Payments + fluxo completo)
- [x] Testes de migrations (Bloco B1 — `__EFMigrationsHistory` + 10 tabelas verificadas)
- [x] Rodar dotnet test (UnitTests — 244 verdes; IntegrationTests — 66 verdes)

---

## Fase 7 — Cloud/Azure

> Status global: **CONCLUÍDA (2026-05-12)** — preparação para Azure App Service/Container Apps, Azure Database for PostgreSQL, Azure Blob Storage (com Azurite local opcional), Application Insights opt-in, ForwardedHeaders condicional, CorrelationId middleware + Serilog enrich, health check `azure-blob` quando provider=AzureBlob. Service Bus e Redis intencionalmente **adiados** (sem consumidor real — registrados em `docs/cloud-azure.md` como roadmap). Key Vault apenas documentado. Build verde, 244 unit + 66 integration tests verdes.

- [x] Preparar configuração para Azure App Service ou Container Apps (Dockerfile expõe 8080; `WEBSITES_PORT` documentado; ForwardedHeaders condicional)
- [x] Preparar connection string por variável de ambiente (já fazia; SSL/Postgres documentado em `docs/cloud-azure.md`)
- [x] Preparar Azure Blob Storage (provider configurável; Azurite local opcional via `docker compose --profile azurite up`; health check `azure-blob` quando provider=AzureBlob)
- [x] Preparar Application Insights (opt-in via `ApplicationInsights__ConnectionString`; nenhum custo quando ausente)
- [x] Preparar Key Vault (documentado em `docs/cloud-azure.md` com snippet de 3 linhas; **não** adicionado ao código para evitar overengineering)
- [N/A] Preparar Azure Service Bus (deferido — sem IntegrationEvent publicado hoje; roadmap em `docs/cloud-azure.md`)
- [N/A] Preparar Redis/cache (deferido — sem hot path identificado; roadmap em `docs/cloud-azure.md`)
- [x] Criar health checks compatíveis com cloud (`/health`, `/health/ready`, `/health/live`; postgres + storage; tabela de probes em `docs/cloud-azure.md`)

---

## Fase 8 — Documentação e Polish

> Status global: **CONCLUÍDA (2026-05-14)** — README.md completo + 7 docs em `docs/` (architecture, database, api, authentication, testing, decisions, cloud-azure) + `.env.example` consistente. Build verde (0 erros, 0 avisos, ~2,4 s, 6/6 projetos). 244 unit tests verdes (264 ms) + 66 integration tests verdes (6 s). Revisão de código morto / `dotnet format` permanece como evolução opcional pós-projeto; não bloqueia o fechamento.

- [x] Criar README.md (completo — stack, quick start, estrutura, env vars, status)
- [x] Documentar arquitetura (`docs/architecture.md` — camadas, agregados, VOs, fluxo de request)
- [x] Documentar como rodar localmente (README seção "Quick start" + `docs/architecture.md` seção "Como executar")
- [x] Documentar Docker (README + `docs/architecture.md`; docker-compose com profile `azurite`)
- [x] Documentar migrations (`docs/database.md` seção "Migrations" + canonical commands)
- [x] Documentar testes (`docs/testing.md` — pirâmide, NSubstitute, FluentAssertions, Testcontainers, PostgresFixture, CustomWebApplicationFactory, comandos, cuidados Docker)
- [x] Documentar variáveis de ambiente (`.env.example` + README + `docs/cloud-azure.md` seção 2)
- [x] Documentar principais endpoints (`docs/api.md` — 33 paths, ProblemDetails, exemplos)
- [~] Revisar nomes e responsabilidades (revisão indireta via Fases 2–7; passagem dedicada de polish não realizada — opcional)
- [~] Remover código morto (não houve passagem dedicada — opcional; 0 warnings no build indica baixa probabilidade de morto óbvio)
- [x] Rodar build final (2026-05-14: 0 erros, 0 avisos, 6/6 projetos, ~2,4 s)
- [x] Rodar testes finais (2026-05-14: 244 unit verdes 264 ms + 66 integration verdes 6 s)

**Fase oficialmente fechada em 2026-05-14.** Adicionado também `.env.example` corrigido (linha 3 → `docs/cloud-azure.md`) e `docs/authentication.md` + `docs/testing.md` + `docs/decisions.md` criados.
