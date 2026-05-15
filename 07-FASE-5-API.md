# Fase 5 — API

> **Status: CONCLUÍDA E VALIDADA EM RUNTIME (2026-05-10).** 7 controllers REST + DevAuthController + GlobalExceptionHandler + JWT + Authorization + Swagger Bearer + CORS configurável + ProblemDetails padronizado. Build 6/6 verde, 141 testes verdes. API smoke-tested em runtime contra Postgres real — 33 paths expostos no Swagger; fluxos anonymous/customer/admin validados; ProblemDetails de validação emitindo `errors{}` por propriedade; not-found/forbidden/unauthorized devolvendo statuses corretos.

## Objetivo

Expor os casos de uso via HTTP para consumo de um frontend separado.

A API não deve conter regra de negócio.

## Configurações

- [x] Configurar DI de todas as camadas. (`Program.cs` chama `AddApplication()` + `AddInfrastructure(...)` + registra `JwtTokenService`, `HttpCurrentUserService` substituindo `ICurrentUserService`.)
- [x] Configurar Swagger.
- [x] Configurar Swagger com JWT. (`AddSecurityDefinition("Bearer", ...)` + `AddSecurityRequirement`)
- [x] Configurar CORS. (`CorsSettings.AllowedOrigins`, `AddDefaultPolicy`)
- [x] Configurar Authentication. (`AddJwtBearer` com `TokenValidationParameters` completos)
- [x] Configurar Authorization. (policies `AdminOnly` e `CustomerOrAdmin`)
- [x] Configurar tratamento global de exceções. (`IExceptionHandler` + `app.UseExceptionHandler()`)
- [x] Configurar Health Checks. (mantidos da Fase 1+4 — Postgres + storage local)
- [N/A] Configurar versionamento. (Não vimos necessidade no MVP — plano marcou como "se fizer sentido")

## Autenticação e autorização

Perfis: Admin, Customer.

- [x] Configurar JWT Bearer. (HS256, key via Options/env var)
- [x] Criar endpoint de login ou mock inicial. (`POST /api/auth/dev-token` em `DevAuthController` — **somente em Development**; produz JWT com claims `sub`/`email`/`role`)
- [x] Proteger endpoints administrativos. (`[Authorize(Policy = "AdminOnly")]` em writes de produto/categoria, status de pedido, simulate de payment)
- [x] Proteger endpoints de cliente. (`[Authorize(Policy = "CustomerOrAdmin")]` em carrinho/pedido/pagamento + checks de ownership)
- [x] Garantir que cliente só veja seus próprios pedidos. (Controllers fazem `GetOrderByIdQuery` e comparam `order.CustomerId == currentUser.UserId`; Admin bypassa)
- [x] Garantir que cliente só edite seu próprio carrinho. (Mesma estratégia em CartsController + CreateOrderFromCart valida cart.CustomerId antes)

## Endpoints de Produtos

- [x] POST /api/products — Admin
- [x] PUT /api/products/{id} — Admin
- [x] PATCH /api/products/{id}/activate — Admin
- [x] PATCH /api/products/{id}/deactivate — Admin
- [x] GET /api/products/{id} — anonymous
- [x] GET /api/products?page=&pageSize= — anonymous
- [x] GET /api/products/search?term=&categoryId=&isActive=&page=&pageSize= — anonymous
- [x] PATCH /api/products/{id}/stock — Admin
- [x] POST /api/products/{id}/images (multipart, IFormFile) — Admin

## Endpoints de Categorias

- [x] POST /api/categories — Admin
- [x] PUT /api/categories/{id} — Admin
- [x] PATCH /api/categories/{id}/activate — Admin
- [x] PATCH /api/categories/{id}/deactivate — Admin
- [x] GET /api/categories?activeOnly= — anonymous
- [x] GET /api/categories/{slug} — anonymous

## Endpoints de Clientes

- [x] POST /api/customers — anonymous (registro público)
- [x] GET /api/customers/{id} — Customer (próprio) ou Admin
- [x] PUT /api/customers/{id} — Customer (próprio) ou Admin
- [x] POST /api/customers/{id}/addresses — Customer (próprio) ou Admin
- [x] PATCH /api/customers/{id}/addresses/{addressId}/main — Customer (próprio) ou Admin
- [x] GET /api/addresses/zipcode/{zipcode} — anonymous
- [x] GET /api/customers/{customerId}/orders?page=&pageSize= — Customer (próprio) ou Admin (nested em CustomersController)

## Endpoints de Carrinho

- [x] POST /api/carts — Customer (CartId vem do `currentUser.UserId`, não do body — anti-IDOR)
- [x] GET /api/carts/{id} — Customer (dono) ou Admin
- [x] POST /api/carts/{id}/items — Customer (dono)
- [x] PATCH /api/carts/{id}/items/{productId} — Customer (dono) — *rota usa `productId` em vez de `itemId` para alinhar com `UpdateCartItemQuantityCommand` da Application*
- [x] DELETE /api/carts/{id}/items/{productId} — Customer (dono)
- [x] DELETE /api/carts/{id}/items — Customer (dono)
- [x] POST /api/carts/{id}/coupon/preview — Customer (dono) — *remapeado de `/api/orders/{id}/coupon` do plano*
- [x] POST /api/carts/{id}/shipping/calculate — Customer (dono) — *remapeado de `/api/orders/{id}/shipping/calculate` do plano*

## Endpoints de Pedidos

- [x] POST /api/orders — Customer (com pré-check de ownership via GetCartQuery antes de chamar handler)
- [x] GET /api/orders/{id} — Customer (dono) ou Admin
- [x] GET /api/customers/{customerId}/orders — atendido em CustomersController (nested resource)
- [x] PATCH /api/orders/{id}/status — Admin
- [x] PATCH /api/orders/{id}/cancel — Customer (dono) ou Admin
- [~] POST /api/orders/{id}/coupon — **remapeado para `POST /api/carts/{id}/coupon/preview`**. Motivo: o use case `ApplyCouponPreviewQuery` opera sobre **cartId** (cupom é aplicado de fato dentro de `CreateOrderFromCartCommand`); manter o caminho em `orders` exigiria mudar contrato da Application.
- [~] POST /api/orders/{id}/shipping/calculate — **remapeado para `POST /api/carts/{id}/shipping/calculate`** pelo mesmo motivo.

## Endpoints de Pagamentos

- [x] POST /api/payments — Customer (dono do pedido) ou Admin (pré-check via GetOrderByIdQuery)
- [x] POST /api/payments/{id}/simulate-approval — Admin
- [x] POST /api/payments/{id}/simulate-refusal — Admin
- [x] GET /api/payments/{id} — Customer (dono via GetOrderByIdQuery) ou Admin (extra, não estava no plano mas é trivial e útil)

## Tratamento de erros

- [x] **400** — `FluentValidation.ValidationException` (com `errors{}` por propriedade) **e** `Store.Domain.Exceptions.DomainException` (base).
- [x] **401** — sem token / token inválido / expirado (handled pelo middleware do JwtBearer).
- [x] **403** — `[Authorize]` reprovou role **ou** controller chamou `Forbid()` (cliente acessando recurso alheio).
- [x] **404** — `Store.Application.Common.NotFoundException`.
- [x] **409** — `InsufficientStockException`, `InvalidOrderStatusTransitionException`, `InvalidPaymentStatusTransitionException`, `InvalidCouponException`. Os dois últimos incluem `extensions.from`/`extensions.to`.
- [x] **500** — fallback genérico. Em **Development**, inclui `extensions.exception` com a stacktrace; em **prod**, omitido (failure-safe).

Todos os payloads seguem RFC 7807 (`application/problem+json`) com `traceId` populado a partir de `Activity.Current?.Id ?? HttpContext.TraceIdentifier`.

## Critérios de aceite

- [x] Controllers/endpoints são finos. (Cada action: monta command/query → chama handler → devolve resultado; sem regra)
- [x] API chama Application, não Domain diretamente para casos de uso. (DI injeta `ICommandHandler<>`/`IQueryHandler<,>`)
- [x] Swagger documenta endpoints. (33 paths em `/swagger`)
- [x] JWT aparece no Swagger. (Botão "Authorize" presente; lock em endpoints protegidos)
- [x] CORS configurável. (`CorsSettings.AllowedOrigins`; em prod fica vazio = sem origins permitidas; em dev libera localhost:3000/5173)
- [x] Erros são padronizados. (`ProblemDetails` em todas as falhas)
- [x] Build passa. (6/6, 0 erros, 0 avisos)
- [x] API sobe. (Validado em runtime contra Postgres real; healthchecks 200; smoke-test ponta a ponta)

## Decisões técnicas tomadas

- **Sem MediatR** (decisão da Fase 3 mantida) — controllers injetam handlers direto via DI.
- **Login mock (`/api/auth/dev-token`)** em vez de Identity completa — Identity é Fase 7+. Endpoint só responde em `IHostEnvironment.IsDevelopment()`; em prod, retorna 404 (failure-safe).
- **`HttpCurrentUserService` substitui `ICurrentUserService`** — implementa lendo claims do `HttpContext`. Registrado em `Program.cs` antes de `AddInfrastructure` (que não registra esse contrato).
- **Roles via claims do JWT, não no `ICurrentUserService`** — autorização usa `[Authorize(Roles = ...)]` e `User.IsInRole(...)`; `ICurrentUserService` continua expondo só `UserId`/`UserEmail`/`IsAuthenticated`. Justificativa: roles são detalhe de auth, não de Application.
- **`IExceptionHandler` (.NET 8)** em vez de middleware tradicional — padrão moderno. Serializado com `WriteAsJsonAsync(problem, problem.GetType(), ...)` para preservar membros de classes derivadas (`ValidationProblemDetails.Errors`).
- **`POST /api/orders/{id}/coupon` e `/shipping/calculate` remapeados para `POST /api/carts/{id}/...`** — necessário porque os use cases (`ApplyCouponPreviewQuery`, `CalculateShippingQuery`) operam sobre cartId. Manter os caminhos em `orders` exigiria mudar contrato da Application (fora do escopo da Fase 5).
- **`{itemId}` virou `{productId}`** nas rotas de carrinho — alinhamento com `UpdateCartItemQuantityCommand`/`RemoveCartItemCommand` que recebem ProductId.
- **CORS default em prod = vazio** — failure-safe; admin precisa explicitamente listar origins.
- **JWT key vazia em `appsettings.json`** — força configuração via env var `Jwt__Key` em prod. Em dev, key forte default em `appsettings.Development.json`.
- **Anti-IDOR em writes do cliente** — controllers fazem GET prévio (carrinho/pedido) e validam `currentUser.UserId == resource.CustomerId` antes de chamar o handler que muta. Bypass para Admin.

## Pacotes NuGet

Nenhum adicional. `Microsoft.AspNetCore.Authentication.JwtBearer 8.0.10` (Fase 1) traz transitivamente `System.IdentityModel.Tokens.Jwt` para gerar tokens.

## Validação em runtime (smoke-tests)

```text
GET  /health                         → 200 "Healthy"
GET  /health/live                    → 200
GET  /health/ready                   → 200 "Healthy"  (Postgres + storage-local)
GET  /api/categories                 → 200 (anonymous)
GET  /api/products                   → 200 (anonymous)
POST /api/categories sem token       → 401
POST /api/categories token Customer  → 403
POST /api/categories token Admin     → 201 + { id }
GET  /api/categories/eletronicos     → 200 + CategoryDto
POST /api/categories slug duplicado  → 400 (ProblemDetails)
POST /api/categories slug curto      → 400 (ValidationProblemDetails com errors{Name,Slug})
GET  /api/categories/inexistente     → 404 (ProblemDetails detail="Category 'inexistente' não encontrado.")
Swagger /swagger/v1/swagger.json     → 33 paths
```

## Próximos passos

Avançar para **Fase 6 — Testes** (validators/handlers/integração com Testcontainers).

## Prompt para o Claude Code

```text
Implemente a Fase 5 API.

Crie endpoints REST para os principais fluxos.
Não coloque regra de negócio nos controllers.
Configure JWT, Swagger com autenticação, CORS e tratamento global de exceções.
Ao final, rode dotnet build, teste a subida da API e atualize os checklists e 99-PROGRESSO.md.
```
