# Fase 6 — Testes

## Objetivo

Garantir qualidade das regras de domínio, casos de uso e principais fluxos da API.

> Status: **FASE 6 CONCLUÍDA (2026-05-12)** — Bloco A (244 unit tests), Bloco B1 (infra + health + auth + migration), Bloco B2 (endpoints por agregado + fluxo completo). Total: **244 unit tests verdes** + **66 integration tests verdes**. Build: 0 erros, 0 avisos.

## Testes unitários de domínio (cobertos pela Fase 2)

- [x] Produto não pode ter preço negativo.
- [x] Produto não pode ter estoque negativo.
- [x] Produto inativo não pode ser vendido.
- [x] Produto sem estoque não pode ser vendido.
- [x] Preço promocional não pode ser maior que preço original.
- [x] Carrinho não aceita quantidade menor ou igual a zero.
- [x] Carrinho recalcula total ao adicionar item.
- [x] Carrinho recalcula total ao remover item.
- [x] Pedido não pode ser criado sem itens.
- [x] Pedido não pode ser criado sem cliente.
- [x] Pedido não pode ser criado sem endereço.
- [x] Pedido cancelado não pode ser enviado.
- [x] Pedido entregue não pode ser cancelado diretamente.
- [x] Cupom expirado não pode ser usado.
- [x] Cupom inativo não pode ser usado.
- [x] Cupom não pode gerar total negativo.
- [x] Email inválido não pode criar Customer.
- [x] Address deve validar CEP e dados mínimos.

## Testes unitários de Application (Fase 6 Bloco A — 2026-05-11)

- [x] CreateProduct valida entrada.
- [x] CreateProduct impede SKU duplicado.
- [x] UpdateStock chama repositório corretamente.
- [x] CreateCustomer impede e-mail duplicado.
- [x] AddItemToCart valida estoque.
- [x] CreateOrderFromCart valida carrinho.
- [x] ApplyCoupon valida regras.
- [x] CreatePayment chama gateway.
- [x] PaymentApproved altera status do pedido.

## Testes de validators (Fase 6 Bloco A — 2026-05-11)

- [x] CreateProductValidator.
- [x] UpdateProductValidator.
- [x] CreateCustomerValidator.
- [x] AddCartItemValidator.
- [x] CreateOrderValidator.
- [x] CreatePaymentValidator.

## Testes de integração

Usar Testcontainers com PostgreSQL.

### Bloco B1 — Infra mínima + 3 suites (2026-05-11)

- [x] Subir PostgreSQL via Testcontainers (`PostgresFixture` com postgres:16-alpine).
- [x] Aplicar migrations nos testes (`MigrateAsync` em `PostgresFixture.InitializeAsync`).
- [x] Validar endpoint protegido por JWT (`POST /api/categories` com Admin → 201).
- [x] Validar 401 sem token (`POST /api/categories` anônimo).
- [x] Validar 403 sem perfil correto (`POST /api/categories` com role Customer).

### Bloco B2 — Endpoints por agregado (CONCLUÍDO — 2026-05-12)

- [x] Criar produto via endpoint (`ProductsEndpointsTests` — 11 testes: create/update/stock/activate/deactivate/list/search).
- [x] Listar produtos com paginação.
- [x] CRUD de categoria (`CategoriesEndpointsTests` — 8 testes).
- [x] Criar cliente (`CustomersEndpointsTests` — 12 testes).
- [x] Adicionar endereço.
- [x] Buscar endereço por CEP com fake (`FakeZipCodeService` registrado no factory).
- [x] Criar carrinho (`CartsEndpointsTests` — 10 testes: create/addItem/updateQty/remove/clear).
- [x] Adicionar item ao carrinho.
- [x] Criar pedido a partir do carrinho (`OrdersEndpointsTests` — 9 testes: createFromCart com/sem cupom + applyCouponPreview + cancel + status).
- [x] Simular pagamento aprovado (`PaymentsEndpointsTests` — 6 testes: create + simulateApproval + simulateRefusal + IDOR).
- [x] Validar persistência no banco (consulta direta via DbContext após mutação — `EndToEndFlowTests` cobre o fluxo completo categoria→produto→customer→cart→order→payment).

## Critérios de aceite

- [x] `dotnet test` executa (UnitTests — **244 verdes**; IntegrationTests — **66 verdes**).
- [x] Testes unitários passam (Domain + Application).
- [x] Testes de integração passam (B1 + B2 — 66/66 verdes).
- [x] PostgreSQL dos testes é isolado (container `store_test` efêmero gerenciado pelo Testcontainers, sem dependência do `store-postgres` local).
- [x] Testes não dependem de API externa real (Bloco A: mocks NSubstitute; Bloco B1/B2: `FakeZipCodeService` + `FakePaymentGateway` da Infrastructure em modo `AlwaysApprove`; storage local em pasta temp única por factory).
- [x] Testes são legíveis.
- [x] Cobrem regras de negócio importantes (Domain + handlers de Application + endpoints REST + autorização end-to-end + fluxo completo de compra).

## Decisão técnica (Bloco A)

- Handlers e validators de Application são `internal sealed`. Para não mexer no código de produção, os testes resolvem handlers/validators via `ServiceProvider` real, chamando `services.AddApplication()` (que registra tudo por reflexão, inclusive validators internos com `includeInternalTypes: true`). Repositórios, UoW e serviços externos são `Substitute.For<T>()` (NSubstitute) registrados antes do `AddApplication`. Helper: `tests/Store.UnitTests/Application/_Infra/ApplicationTestHost.cs`.
- Nenhum arquivo de Domain/Application/Infrastructure/Api foi modificado.

## Decisão técnica (Bloco B2)

- Sem `Respawn`: cada teste isola seus próprios dados via **GUIDs únicos por execução** (helpers `UniqueSlug`/`UniqueSku`/`UniqueEmail` em `IntegrationTestBase`). Banco compartilhado entre testes da mesma execução, mas linhas não colidem.
- Persistência verificada via `Factory.Services.CreateScope()` + `StoreDbContext` direto, lendo o estado imediatamente após a mutação HTTP.
- `EndToEndFlowTests.FullPurchaseFlow_FromCategoryToPaidOrder_PersistsInDatabase` é o teste-âncora do fluxo: cria categoria → produto → cliente → endereço → cart → addItem → applyCouponPreview → createOrderFromCart → createPayment → simulateApproval → verifica `Order.Status == Paid` no banco.

## Decisão técnica (Bloco B1)

- `Program.cs` é Minimal Hosting: `WebApplication.CreateBuilder(args)` é chamado, e `builder.Configuration.GetConnectionString(...)` é lido **antes** de `builder.Build()`. O `ConfigureAppConfiguration` do `WebApplicationFactory` é executado **dentro** de `Build()`, tarde demais para esses pontos.
- Solução: injetar configuração via **environment variables** no construtor de `CustomWebApplicationFactory` (lidas naturalmente pelo `ConfigurationManager` no `CreateBuilder`). Chaves usadas: `ConnectionStrings__DefaultConnection`, `Jwt__Issuer/Audience/Key/ExpirationMinutes`, `Storage__Provider/LocalBasePath/PublicBaseUrl`.
- `ConfigureServices` da Factory é usado apenas para substituir `IZipCodeService` (HttpClient real → `FakeZipCodeService`). `IPaymentGateway` não precisa ser substituído (Infrastructure já registra `FakePaymentGateway` em modo `AlwaysApprove`).
- Migration é aplicada uma vez em `PostgresFixture.InitializeAsync` via `DbContext` standalone (`MigrateAsync`), antes de qualquer teste rodar. O fixture é compartilhado por uma `IntegrationCollection`.
- Nenhum arquivo de Domain/Application/Infrastructure/Api foi modificado (`public partial class Program {}` já existia em `Program.cs:149`).

## Prompt para o Claude Code

```text
Implemente a Fase 6 de testes.

Crie testes unitários para domínio e application.
Crie testes de integração usando Testcontainers com PostgreSQL.
Não dependa de serviços externos reais nos testes.
Ao final, rode dotnet test e atualize os checklists e 99-PROGRESSO.md.
```
