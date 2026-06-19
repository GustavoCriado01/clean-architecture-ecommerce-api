# Arquitetura

## Princípios

- **Clean Architecture** — dependências apontam sempre para dentro. `Store.Api` depende de `Store.Application` e `Store.Infrastructure`. `Store.Application` depende só de `Store.Domain`. `Store.Domain` não depende de ninguém.
- **DDD tático** — agregados com invariantes protegidos, entidades com comportamento, Value Objects para conceitos importantes.
- **Domínio rico** — regras de negócio dentro do agregado, não em "services anêmicos".
- **Sem MediatR** — handlers/validators resolvidos por DI direto; validator chamado dentro do handler. Justificativa em [decisions.md](decisions.md).

## Camadas

```
┌──────────────────────────────────────────────────────────────┐
│  Store.Api (controllers, auth, exception handler, middleware)│
│  - Entry point HTTP                                           │
│  - JWT + policies (AdminOnly / CustomerOrAdmin)               │
│  - ProblemDetails RFC 7807                                    │
│  - Serilog + CorrelationId                                    │
└─────────────────────┬────────────────────────────────────────┘
                      │ depende de
                      ▼
┌──────────────────────────────────────────────────────────────┐
│  Store.Application (use cases)                                │
│  - Commands / Queries (records)                               │
│  - Handlers (internal sealed)                                  │
│  - Validators (FluentValidation, internal sealed)              │
│  - DTOs (output)                                              │
│  - Abstrações: IRepo*, IUnitOfWork, ICurrentUserService,      │
│    IZipCodeService, IShippingService, IPaymentGateway,        │
│    IFileStorageService, IDateTimeProvider                     │
└────────────┬────────────────────────────┬────────────────────┘
             │                            │
       depende de                  depende de (injeção; sem ref direto)
             ▼                            ▼
┌──────────────────────────┐   ┌──────────────────────────────┐
│  Store.Domain            │   │  Store.Infrastructure         │
│  - Entidades + agregados │   │  - EF Core + StoreDbContext   │
│  - Value Objects         │   │  - Configurations             │
│  - Domain Events         │   │  - Repositórios (7)           │
│  - Exceptions tipadas    │   │  - UnitOfWork                 │
│  - Sem deps externas     │   │  - ViaCep (HttpClient)        │
└──────────────────────────┘   │  - Storage (Local/AzureBlob)  │
                               │  - PaymentGateway fake        │
                               │  - Shipping configurável      │
                               └──────────────────────────────┘
```

Setas só apontam para dentro. Infrastructure implementa interfaces declaradas em Application; Application referencia apenas Domain.

## Agregados (Store.Domain)

| Agregado | Raiz | Invariantes principais |
|---|---|---|
| Product | `Product` | Preço > 0; estoque ≥ 0; preço promocional ≤ preço; só vende ativo e com estoque |
| Category | `Category` | Slug único; activate/deactivate idempotente |
| Customer | `Customer` | Email válido (Value Object); 1 endereço principal por vez |
| Cart | `Cart` | Quantidade > 0 por item; recálculo automático de total |
| Order | `Order` | Sem itens → não pode criar; transições de status válidas (`Pending → Paid → Shipped → Delivered`; `Cancel` só antes de Shipped); cupom não pode gerar total negativo |
| Payment | `Payment` | Transições: `Pending → Approved` ou `Pending → Refused`; aprova → publica `PaymentApprovedDomainEvent`, atualiza Order |
| Coupon | `Coupon` | Expirado ou inativo não pode ser aplicado |
| AdminUser | `AdminUser` | Identidade admin separada do Customer; 1 `AdminRole` por usuário (RBAC) |
| InventoryMovement | `InventoryMovement` | Livro-razão IMUTÁVEL de estoque (movimentação física) |
| AdminAuditLog | `AdminAuditLog` | Trilha IMUTÁVEL de AÇÕES administrativas (quem/o quê/recurso); só `Add` + leitura |
| OperationalAlert | `OperationalAlert` | Notificação acionável deduplicada; `Raise/RegisterOccurrence/Reopen` (severidade só escala); ciclo Open→Acknowledged→Resolved/Ignored (ADR-041) |
| FinancialReconciliationRun | `FinancialReconciliationRun` | Fechamento por período/provider; totais (bruto/líquido/taxa/estorno/diferença) + itens divergentes; `Start`/`Complete`/`Fail` (ADR-042) |
| FinancialReconciliationItem | `FinancialReconciliationItem` (filho do Run) | Divergência classificada interno × gateway; `MarkReviewed`/`Ignore`/`Resolve` (ADR-042) |

> **Saneamento diário (ADR-043):** `IConsistencyCheckService` (Application) é um *orquestrador*
> sem estado próprio — reusa os serviços idempotentes (resiliência, reserva, frete, estorno,
> issue, alerta) e lê lacunas via `IConsistencyCheckQueries` (Infra, read-only). Não é agregado
> nem cria tabela; classifica cada inconsistência (`ConsistencyAction`) e loga o resumo.

Cada raiz herda de `AggregateRoot` (ou `Entity` para os logs); eventos de domínio são acumulados em memória (`_domainEvents`) e podem ser lidos antes do commit do UoW.

> **`AdminAuditLog` × `InventoryMovement`** (ADR-031): conceitos distintos. O
> primeiro registra a **ação de negócio** do admin (ex.: "alterou o preço");
> o segundo, a **movimentação física** de estoque (ex.: "reserva consumida").
> A auditoria é registrada explicitamente nos use cases via `IAdminAuditLogger`
> (Application), na mesma transação da ação, e é no-op para não-admin.

## Value Objects

| VO | Conteúdo | Persistência |
|---|---|---|
| `Money` | `Amount` (decimal) + `Currency` (3 chars) | Owned type → colunas `*_Amount`, `*_Currency` |
| `Email` | `string` normalizado | Converter para `varchar(256)` |
| `Sku` | `string` em maiúsculo, sem espaços | Converter para `varchar(50)` |
| `Address` | Street/Number/Complement/Neighborhood/City/State/ZipCode/Country | Owned type → colunas planas |

Validados no construtor; lançam `ArgumentException` (caso técnico) ou `DomainException` específica.

## Erros e exceções

- **`DomainException`** — base abstrata.
- Subtipos: `InsufficientStockException`, `InvalidCouponException`, `InvalidOrderStatusTransitionException`, `InvalidPaymentStatusTransitionException`.
- **`NotFoundException`** (Application) — agregado solicitado não existe.
- **`ValidationException`** (FluentValidation) — comando/query inválido antes do handler executar.

Mapeamento HTTP via `GlobalExceptionHandler` (`IExceptionHandler` do .NET 8):

| Tipo | Status | ProblemDetails |
|---|---|---|
| `ValidationException` | 400 | `ValidationProblemDetails` com `errors{}` |
| `NotFoundException` | 404 | `ProblemDetails` |
| `DomainException` e subtipos | 409 | `ProblemDetails` |
| qualquer outro | 500 | `ProblemDetails` genérico |

Stack traces só aparecem em `IsDevelopment()`.

## Validação

- 1 validator por command/query (`internal sealed`, FluentValidation).
- Resolvido por DI dentro do handler: `_validator.ValidateAndThrowAsync(command, ct)`.
- **Sem pipeline MediatR** — decisão consciente. Custo: cada handler tem 1 linha extra; ganho: menos magia, fácil de seguir no debugger.

## Autenticação / Autorização

- JWT HS256 (Issuer/Audience/Key via `JwtSettings`).
- Policies: `AdminOnly`, `CustomerOrAdmin`.
- `ICurrentUserService` (Application) implementado por `HttpCurrentUserService` (Api). Expõe `UserId`/`Email`/`IsAuthenticated`. Roles via `User.IsInRole()` direto nos controllers.
- **Anti-IDOR** — controllers que mutam recurso de usuário fazem GET prévio para verificar ownership antes da mutação (bypass para Admin). Aplicado em Carts/Orders/Payments. Detalhes em [authentication.md](authentication.md).
- **DevAuthController** — emite JWT mock só em Development. Em prod retorna 404.

## Persistência

- EF Core 8 + Npgsql.
- `StoreDbContext` com 7 `DbSet<>` (Product, Category, Customer, Cart, Order, Payment, Coupon).
- 1 `EntityTypeConfiguration` por agregado raiz; Value Objects mapeados como Owned ou Converter.
- **UnitOfWork** — `IUnitOfWork.SaveChangesAsync()` é o único ponto de commit. Mantém Application desacoplada do DbContext.
- Migrations geradas via `dotnet ef migrations add` apontando para `src/Store.Infrastructure` com startup em `src/Store.Api`. `DesignTimeDbContextFactory` provê DbContext para CLI quando a API não está rodando.

Detalhes do schema em [database.md](database.md).

## Serviços externos

| Interface (Application) | Adapter (Infrastructure) | Comportamento |
|---|---|---|
| `IZipCodeService` | `ViaCepZipCodeService` | HTTP via `IHttpClientFactory`, timeout configurável, trata 404 |
| `IShippingService` | `ConfigurableShippingService` | BaseCost + PerItem; frete grátis acima de N itens |
| `IPaymentGateway` | `FakePaymentGateway` | Modos `AlwaysApprove` / `AlwaysRefuse` / `Random` |
| `IFileStorageService` | `LocalFileStorageService` ou `AzureBlobFileStorageService` | Switch por `Storage:Provider`. Local protege path traversal |
| `IDateTimeProvider` | `DateTimeProvider` | `DateTime.UtcNow` em wrapper testável |
| `ICurrentUserService` | `HttpCurrentUserService` | Lê claims do `HttpContext` |

Todos registrados em `Store.Infrastructure/DependencyInjection.cs` via `AddInfrastructure(IConfiguration)`.

## Observabilidade

- **Serilog** Console com `Enrich.FromLogContext`.
- **CorrelationId** — `CorrelationIdMiddleware` lê/gera `X-Correlation-Id`, ecoa na resposta, empurra para `LogContext` (todos os logs estruturados ganham `{CorrelationId}`).
- **Health checks** — `/health` (todos), `/health/ready` (Postgres + storage), `/health/live` (200 sem dependências).
- **Application Insights** — opt-in via env var; em dev sem env var, não é carregado.
- **Swagger** — só em Development. Em prod a UI fica desligada (a OpenAPI ainda pode ser exposta se desejado, mas hoje está atrás de `IsDevelopment()`).

## Fluxo de uma request (exemplo: criar pedido)

```
POST /api/orders { cartId, addressId, couponCode? }
   │
   ▼
OrdersController.Create  (Authorize CustomerOrAdmin)
   │  - Anti-IDOR: lê Cart, valida que cartOwner == currentUser ou Admin
   │  - resolve CreateOrderFromCartCommandHandler via DI
   ▼
CreateOrderFromCartCommandHandler
   │  - validator.ValidateAndThrowAsync(command)
   │  - cart = cartRepo.GetByIdAsync()
   │  - customer = customerRepo.GetByIdAsync()
   │  - coupon = (couponCode != null) ? couponRepo.GetByCode() : null
   │  - product[] = productRepo.GetByIds(items)
   │  - shipping = shippingService.Calculate(...)
   │  - order = Order.CreateFromCart(cart, customer, address, coupon, shipping, dateTime.UtcNow)
   │     │  ← agregado valida invariantes (sem itens, coupon expirado, total negativo)
   │     │  ← OrderCreatedDomainEvent acumulado
   │  - orderRepo.Add(order); cart.Clear()
   │  - unitOfWork.SaveChangesAsync()  ← commit transacional
   │  - retorna OrderDto via Mapster
   ▼
Controller serializa OrderDto → 201 Created + Location
```

A request entra fina (DTO de input) e sai fina (DTO de output). Toda a regra está no agregado e no handler — controller só orquestra.

## Como executar

Três caminhos:

1. **Postgres em Docker, API via dotnet:**
   ```bash
   docker compose up -d postgres
   dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api
   dotnet run --project src/Store.Api
   ```
2. **Tudo em Docker:**
   ```bash
   docker compose up -d
   ```
3. **Com Azurite (para testar provider AzureBlob localmente):**
   ```bash
   docker compose --profile azurite up -d
   # configurar Storage__Provider=AzureBlob + connection string do Azurite
   ```

Detalhes de deploy em cloud: [cloud-azure.md](cloud-azure.md).

## Observabilidade (ADR-049)

Camada transversal de logs estruturados: `ICorrelationContext` (abstração na Application,
`AsyncLocal` na Infrastructure) carrega o `correlationId` em HTTP e Worker; `LogFields`/`LogEvents`
padronizam propriedades e nomes de evento; Serilog grava JSONL em arquivo por processo
(`CompactJsonFormatter`). Domain permanece sem logging. Sanitização e helpers ficam na
Infrastructure (`Observability/`). Detalhes em [observability.md](observability.md).
