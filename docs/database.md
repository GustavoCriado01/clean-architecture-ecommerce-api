# Banco de dados

PostgreSQL 16. EF Core 8 + Npgsql 8. **Code-first** com `EntityTypeConfiguration` por agregado raiz.

## Esquema

10 tabelas geradas pela migration `InitialCreate`:

| Tabela | Origem | Notas |
|---|---|---|
| `Carts` | `Cart` agregado | FK opcional para `Customers` |
| `CartItems` | child de `Cart` | Owned-equivalent persistido como tabela própria; cascade delete |
| `Categories` | `Category` agregado | `Slug` único |
| `Coupons` | `Coupon` agregado | `Code` único |
| `Customers` | `Customer` agregado | `Email` único |
| `CustomerAddresses` | child de `Customer` | Endereços do cliente; 1 principal por vez |
| `Orders` | `Order` agregado | `OrderNumber` único; endereço de entrega serializado inline (Address Value Object) |
| `OrderItems` | child de `Order` | Snapshot do produto no momento do pedido (nome, preço, sku) |
| `Payments` | `Payment` agregado | FK para `Orders` |
| `Products` | `Product` agregado | `Sku` único; FK para `Categories` |

Tabela auxiliar gerenciada pelo EF: `__EFMigrationsHistory`.

Tabelas adicionadas por migrations posteriores (RBAC + auditoria):

| Tabela | Origem | Notas |
|---|---|---|
| `AdminUsers` | `AdminUser` agregado | Identidade administrativa separada; `Email` único; `Role` como string |
| `AdminAuditLogs` | `AdminAuditLog` | Trilha **imutável** de ações admin; `Action`/`EntityType`/`AdminRoleSnapshot` como string; `BeforeJson`/`AfterJson`/`MetadataJson` em **`jsonb`** |
| `AdminAccessLogs` | `AdminAccessLog` | Log **append-only** de acesso/autenticação admin (login ok/falho, inativo/bloqueado, 401/403); `Event` como string; e-mail **mascarado**. Migration `AddAdminAccessLogAndLockout`. Ver ADR-033 |
| `InventoryMovements` | `InventoryMovement` | Livro-razão imutável de estoque |
| `AbandonedCartRecoveries` | `AbandonedCartRecovery` | Recuperação de carrinho abandonado; `CartId` e `TokenHash` **únicos**; `Status` como string; ver `docs/abandoned-cart.md` |

A migration `AddAbandonedCartRecovery` também adicionou `Carts.CreatedAt`/`Carts.UpdatedAt`
(default `now()`, índice em `UpdatedAt`) e `Customers.AcceptsMarketingEmails` (default `true`,
opt-in de marketing/LGPD).

Índices de `AbandonedCartRecoveries`: `IX_AbandonedCartRecoveries_CartId` (unique),
`IX_AbandonedCartRecoveries_TokenHash` (unique), `IX_AbandonedCartRecoveries_CustomerId`.

Índices de `AdminAuditLogs`: `IX_AdminAuditLogs_CreatedAt`, `IX_AdminAuditLogs_AdminUserId`,
`IX_AdminAuditLogs_Action`, `IX_AdminAuditLogs_EntityType`, `IX_AdminAuditLogs_EntityType_EntityId`.

Índices de `AdminAccessLogs`: `IX_AdminAccessLogs_CreatedAt`, `IX_AdminAccessLogs_Event`,
`IX_AdminAccessLogs_AdminUserId`. A migration `AddAdminAccessLogAndLockout` também adicionou as
colunas de lockout em `AdminUsers` (`FailedLoginAttempts` default 0, `FirstFailedLoginAt`,
`LockoutUntil`).

## Índices (14 índices custom + PKs)

- `IX_Categories_Slug` (unique)
- `IX_Coupons_Code` (unique)
- `IX_Customers_Email` (unique)
- `IX_Orders_OrderNumber` (unique)
- `IX_Products_Sku` (unique)
- `IX_Products_CategoryId`
- `IX_Orders_CustomerId`
- `IX_Carts_CustomerId`
- `IX_Carts_UpdatedAt` (varredura de carrinhos abandonados)
- `IX_CartItems_CartId`
- `IX_CartItems_ProductId`
- `IX_CustomerAddresses_CustomerId`
- `IX_OrderItems_OrderId`
- `IX_OrderItems_ProductId`
- `IX_Payments_OrderId`

## Value Objects → colunas

| VO | Mapeamento |
|---|---|
| `Money` (Amount + Currency) | Owned type: cada uso vira 2 colunas `{prop}_Amount` (`numeric(18,2)`) + `{prop}_Currency` (`varchar(3)`) |
| `Email` | ValueConverter para `varchar(256)`; comparator de igualdade case-insensitive |
| `Sku` | ValueConverter para `varchar(50)` em maiúsculo |
| `Address` | Owned type: colunas planas `Street/Number/Complement/Neighborhood/City/State/ZipCode/Country` |

Conversões ficam em `src/Store.Infrastructure/Persistence/Conversions/`.

## Migrations

Comandos canônicos:

```bash
# Criar nova migration (a partir do estado atual do modelo)
dotnet ef migrations add <NomeDaMigration> \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Aplicar no banco apontado pela connection string da API
dotnet ef database update \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Reverter para uma migration específica
dotnet ef database update <NomeDaMigration> \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Gerar script SQL idempotente (útil em CI/CD)
dotnet ef migrations script --idempotent \
  -p src/Store.Infrastructure \
  -s src/Store.Api \
  -o migrations.sql
```

### `DesignTimeDbContextFactory`

A CLI do EF precisa instanciar o `DbContext` sem subir a API. `src/Store.Infrastructure/Persistence/DesignTimeDbContextFactory.cs` provê um factory dedicado que lê uma connection string de fallback. Não é usado em runtime — só pelo `dotnet ef`.

### Migrations em produção

**Não rodar `MigrateAsync` no startup** em ambientes com mais de 1 réplica (App Service Plan com scale-out, Container Apps com `replicas > 1`). Risco de race condition no schema. Rodar manualmente ou via CI/CD com a connection string apropriada:

```bash
dotnet ef database update \
  -p src/Store.Infrastructure \
  -s src/Store.Api \
  --connection "Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require"
```

Em dev local e nos testes de integração (Testcontainers) a migration é aplicada por `PostgresFixture` no startup do container — 1 processo, sem race.

## Connection string

Sempre via `ConnectionStrings__DefaultConnection` (env var). Formato Postgres padrão. SSL obrigatório no Azure Database for PostgreSQL.

Exemplos:

```text
# Dev (Docker compose)
Host=localhost;Port=5432;Database=store;Username=store;Password=store

# Azure
Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require;Trust Server Certificate=true
```

Detalhes em [cloud-azure.md](cloud-azure.md) seção 3.

## Convenções

- **Nomes** — `PascalCase` para tabelas/colunas (default do EF), exceto onde a convenção PostgreSQL ditar lowercase via configuração explícita.
- **Tipos** — `numeric(18,2)` para Money; `varchar` com tamanho explícito nos VOs; `timestamp with time zone` para `DateTime` (UTC).
- **Deletes** — não há soft-delete; status de domínio (`IsActive` em Product/Category) trata "soft inativo". OrderStatus.Canceled em Order.
- **Foreign keys** — todas com `OnDelete(DeleteBehavior.Cascade)` para children de agregado (`CartItems`, `OrderItems`, `CustomerAddresses`); referências entre agregados (`Order → Customer`, `Product → Category`, `Payment → Order`) usam `Restrict` ou `NoAction` para preservar integridade.

## Health check

`/health/ready` inclui o check `postgres` (via `AspNetCore.HealthChecks.NpgSql`) que executa `SELECT 1;` contra a connection string. Vermelho se o banco estiver indisponível.

## Repositórios e UnitOfWork

Cada repositório (`ProductRepository`, `CategoryRepository`, etc.) recebe o `StoreDbContext` por DI e expõe métodos focados (`GetByIdAsync`, `GetBySlugAsync`, `ListPagedAsync`, etc.). Nenhum método retorna `IQueryable` — Application nunca constrói query.

`UnitOfWork.SaveChangesAsync()` chama `DbContext.SaveChangesAsync()` e é o único commit. Handlers sempre fecham com essa chamada (exceto queries de leitura).

## Resiliência operacional (ADR-034/035/036)

- **`OrderOperationalIssues`** — fila de inconsistências operacionais. Colunas: `IssueType`,
  `Status`, `Severity` (int), `Description`, `Resolution`, `RetryCount`, `LastError`,
  `MetadataJson` (jsonb), vínculos `OrderId`/`PaymentId`/`ShipmentId`, `CorrelationId`,
  timestamps + `ResolvedByAdminUserId`. Índices: `(Status, Severity)`, `(OrderId, IssueType)`,
  `IssueType`, `CreatedAt`. Distinta de `AdminAuditLogs` e `InventoryMovements`.
- **`Shipments`** — 1 por pedido (índice único em `OrderId`). `Status` (int), `ExternalShipmentId`,
  `TrackingCode`, `LastError`, `RetryCount`. Índice em `Status` (varredura do Worker).
- **`ProcessedExternalEvents`** — idempotência de webhooks; índice **único** `(Provider, ProviderEventId)`.
- **`Payments`** — colunas novas `ExternalPaymentId` (indexada) e `RefundFailureReason`.

Migration: `AddOperationalResilience` (aplicada em dev).

## Snapshots históricos do pedido (ADR-037)

O pedido é documento histórico: congela os dados da compra.

- **`OrderItems`** — colunas de snapshot: `ProductSku`, `ProductImageUrl`, `ProductCategoryId/Name`,
  `OriginalUnitPrice_*` (Money), `UnitPrice_*` (aplicado), `PriceSource` (int 1=Regular,2=Promotional),
  `LineTotal_*` (Money, congelado). `PromotionalUnitPrice` é **derivado** (não persiste).
- **`Orders`** — owned snapshots:
  - `ShippingAddress_*` (agora `OrderAddressSnapshot`: campos do endereço + `RecipientName/Phone/Document`);
  - `CustomerSnapshot_*` (Name/Email/Phone/Document/Type);
  - `CouponSnapshot_*` (Code/Type/Value/Description/DiscountAmount) — opcional;
  - `ShippingSnapshot_*` (Cost/Currency/EstimatedDeliveryDays/DestinationZipCode/ServiceName).
- **`Payments`** — `Provider`, `Installments`, `CardBrand`, `CardLast4` (sem PAN/CVV).
- **`Customers`** — `Document` (CPF/CNPJ) e `Type` (PF/PJ), opcionais (LGPD).

Migration `AddOrderHistoricalSnapshots` (aplicada em dev) com **backfill**: preços derivados do
`UnitPrice` já salvo; produto (SKU/imagem/categoria), cliente e cupom a partir do estado **atual**
(via JOIN), com fallback (`ProductSku='—'`, `CustomerName='Cliente'`, etc.) quando a entidade foi
removida. **Limitação:** não há histórico anterior, então o backfill reflete o estado da migração —
pedidos criados a partir daqui têm o snapshot fiel ao momento da compra.

> Importante (EF Core): cada `Money` owned é uma instância distinta. Reaproveitar a mesma instância
> em duas navegações owned (ex.: `UnitPrice` e `OriginalUnitPrice`) causa
> "owned entity without any reference to its owner" — ver `Order.Create` (helper `Copy`).

## Delete lógico (ADR-038)

`Products`, `Categories`, `Customers` e `Coupons` implementam `ISoftDeletable` com 4 colunas:
`IsDeleted` (bool, default `false`), `DeletedAt` (timestamptz?), `DeletedByAdminUserId` (uuid?),
`DeleteReason` (varchar(500)?). Não há exclusão física desses agregados.

Índices (migration **`AddSoftDelete`**, aplicada em dev):
- **Únicos parciais** (`WHERE "IsDeleted" = false`): `Products.Sku`, `Categories.Slug`, `Customers.Email`,
  `Coupons.Code` — a unicidade vale só entre não removidos, liberando o reuso do identificador após remoção.
- **Compostos** para listagens: `Products(IsDeleted, IsActive, CategoryId)`, `Categories(IsDeleted, IsActive)`,
  `Coupons(IsDeleted, IsActive)`, `Customers(IsDeleted)`.

> **Sem Global Query Filter.** A exclusão de removidos é **explícita** nas queries (repositórios). Queries
> públicas/da Store sempre filtram `IsDeleted = false`; o Admin usa `SoftDeleteScope` (NotDeleted/OnlyDeleted/All)
> via endpoints dedicados. Isso evita esconder indevidamente dados em pedidos, estoque, auditoria e relatórios.

## Idempotência e concorrência (ADR-040)

Defesa em camadas com o **banco como última linha**. Migration **`AddIdempotencyAndUniqueGuards`** (aplicada em dev):

- **`IdempotencyRecords`** (nova): `Scope, Key, RequestHash, Status, ResponseReferenceType/Id, CreatedAt, ExpiresAt, CompletedAt`.
  Índice **único `(Scope, Key)`** — arbitra corridas de requisição; índice em `ExpiresAt` (limpeza/TTL 48h).
- **`Payments`**: índice **único parcial** `UX_Payments_OrderId_Active` = `OrderId WHERE Status NOT IN (3,4)`
  (3=Refused, 4=Canceled) → no máximo 1 pagamento ativo por pedido. **Concurrency token = `xmin`**
  (coluna de sistema do PostgreSQL, sem coluna nova).
- **`InventoryMovements.DedupKey`** (nova): índice **único parcial** `WHERE DedupKey IS NOT NULL`
  (chaves `consume:{orderId}:{productId}`, `refund:…`, `cancel:…`) → sem baixa/movimento dobrado.
- **`EmailLogs.DedupeKey`**: índice **único parcial** (era comum) → e-mail transacional não duplica.
- **`Orders.CartId`** (nova, **não** único): rastreabilidade do carrinho de origem.
- Já existentes reaproveitados: `ProcessedExternalEvents (Provider,ProviderEventId)` único, `Shipments.OrderId` único.

Violação de unicidade (Postgres `23505`) é traduzida pelo `GlobalExceptionHandler` em **409**, transformando
uma corrida perdida em resposta idempotente em vez de efeito duplicado.

## Central de Alertas Operacionais (ADR-041)

Migration **`AddOperationalAlerts`** (aplicada em dev):

- **`OperationalAlerts`** (nova): `Type, Severity, Status, Title, Description, Source, DedupKey,
  OccurrenceCount, FirstOccurredAt, LastOccurredAt`, referências opcionais
  (`EntityType/EntityId, OrderId, PaymentId, ShipmentId, OperationalIssueId, JobName, ProviderName`),
  carimbos/admins de ação (`AcknowledgedAt/ResolvedAt/IgnoredAt` + `*ByAdminUserId`),
  `ResolutionNote, LastError, MetadataJson, CorrelationId, CreatedAt, UpdatedAt`.
- Índice **único parcial** `UX_OperationalAlerts_DedupKey_Active` = `DedupKey WHERE Status IN (1,2)`
  (1=Open, 2=Acknowledged) → no máximo 1 alerta **ativo** por `DedupKey`; arbitra corridas entre
  as várias fontes que levantam alertas. Índices auxiliares em `Status`, `Severity`, `Type` para a busca.

## Reconciliação Financeira / Fechamento (ADR-042)

Migration **`AddFinancialReconciliation`** (aplicada em dev):

- **`FinancialReconciliationRuns`** (nova): execução por período/provider. `Provider`, `PeriodStart`,
  `PeriodEnd`, `Currency`, `Status`, `TriggeredBy`, `StartedByAdminUserId`, `StartedAt`/`FinishedAt`,
  totais em `Money` owned (`TotalInternalGross/ProviderGross/ProviderNet/ProviderFees/Refunded/
  Chargeback/GrossDifference/NetDifference` — colunas `*_Amount`/`*_Currency`), contadores
  (`TotalOrders/Payments/Matched/Divergent/MissingInProvider/MissingInternally`), `FailureReason`,
  `MetadataJson`. Índices em `Provider`, `Status`, `PeriodStart`, `PeriodEnd`, `CreatedAt`.
- **`FinancialReconciliationItems`** (nova): apenas **divergências** (conciliados ficam só nos
  agregados do Run). FK `RunId` (cascade), `OrderId?`/`PaymentId?`, `Provider`, `ExternalPaymentId?`,
  `ExternalOrderReference?`, valores em `Money` owned (`Difference` obrigatório; `Internal`,
  `ProviderGross`, `ProviderNet`, `ProviderFee`, `ProviderRefund`, `Chargeback` opcionais),
  `InternalStatus?`, `ProviderStatus?`, `PaymentMethod?`, `DivergenceType`, `Severity`, `Status`,
  `Reviewed*`, `ReviewNote`, `MetadataJson`. Índices em `RunId`, `PaymentId`, `OrderId`,
  `ExternalPaymentId`, `DivergenceType`, `Severity`, `Status`.
- Idempotência do motor: índices **únicos parciais** `UX_FinReconItems_Run_Payment`
  (`(RunId,PaymentId) WHERE PaymentId IS NOT NULL`) e `UX_FinReconItems_Run_External`
  (`(RunId,ExternalPaymentId) WHERE ExternalPaymentId IS NOT NULL AND PaymentId IS NULL`).
- **Observação (EF):** cada `Money` owned recebe instância própria (não compartilhar entre
  navegações — bug conhecido do projeto). Valores em `numeric(18,2)`.

## Proteção contra erro humano (ADR-044)

Migration **`AddProductConcurrencyToken`** (aplicada em dev) — **sem alteração física de schema**
(`Up`/`Down` vazios):

- **`Products`**: passa a usar o **`xmin`** (coluna de sistema do PostgreSQL) como **concurrency token**
  (`UseXminAsConcurrencyToken`, mesmo padrão de `Payments` no ADR-040). Protege o estoque contra
  *lost update* — um ajuste manual gravado sobre um saldo já alterado por consumo/checkout concorrente
  dispara `DbUpdateConcurrencyException`, traduzida pelo `GlobalExceptionHandler` em **409**
  (`code=concurrency_conflict`, mensagem "O estoque foi alterado por outra operação. Atualize a página").
- Sem novas tabelas/colunas. As demais proteções (motivo/confirmação obrigatórios em cancelamento/estorno,
  prévia + confirmação de saída grande no ajuste, preço/cupom sem zero, nota em alerta crítico) são de
  **domínio/aplicação** e não tocam o schema. Idempotência do ajuste manual reusa `IdempotencyRecords`
  (scope `StockAdjust`).

## Privacidade / LGPD (ADR-045)

Migration **`AddDataPrivacy`** (aplicada em dev):

- **`DataPrivacyRequests`** (nova): solicitações de privacidade do cliente. `CustomerId`,
  `RequestedByCustomerId`, `Type` (int: 1=AccountDeletion…), `Status` (int: 1=Pending…6=Failed),
  `RequestedAt`, `ProcessedAt?`, `ProcessedByAdminUserId?`, `RejectionReason?`, `Notes?`,
  `CustomerNameSnapshot`/`CustomerEmailSnapshot` (sobrevivem à anonimização), `MetadataJson?`,
  `CreatedAt`, `UpdatedAt`. Índices em `CustomerId`, `Status`, `Type`, `CreatedAt`; **único parcial**
  `UX_DataPrivacyRequests_Customer_Pending` = `(CustomerId) WHERE Status = 1` → no máximo uma
  solicitação pendente por cliente.
- **`Customers`** (novas colunas): `IsAnonymized` (default false, indexada), `AnonymizedAt`,
  `AnonymizationReason`, `DeletionRequestedAt`, `TermsAcceptedAt`, `TermsVersion`,
  `PrivacyPolicyAcceptedAt`, `PrivacyPolicyVersion`, `MarketingConsentAcceptedAt`. `CanLogin` e
  `HasPendingDeletionRequest` são **derivados** (ignorados no mapeamento).
- **Anonimização** muda o e-mail para `deleted-customer-{id}@anonymous.local` — único por id, **não**
  conflita com o índice único parcial de e-mail (`WHERE IsDeleted=false`). Endereços (owned em
  `CustomerAddresses`) são removidos; wishlist (`WishlistItems`) via `ExecuteDelete`. Pedidos/pagamentos/
  snapshots/auditoria **não** são tocados.

## Feature Flags / Kill Switch (ADR-046)

Migration **`AddFeatureFlags`** (aplicada em dev):

- **`FeatureFlags`** (nova): `Key` (**único**), `Name`, `Description`, `Category` (int), `IsEnabled`,
  `DefaultValue`, `IsCritical`, `RequiresReasonToChange`, `LastChangedAt?`, `LastChangedByAdminUserId?`,
  `LastChangeReason?`, `MetadataJson?`, `CreatedAt`, `UpdatedAt`. Índices em `Key` (único), `Category`,
  `IsEnabled`, `IsCritical`.
- Seedada de forma **idempotente** no startup a partir do `FeatureFlagCatalog` (cria ausentes, sincroniza
  metadados sem tocar no valor operacional). O `IFeatureFlagService` cacheia em memória (TTL 30s) e cai
  no default do catálogo quando a flag não existe ou o banco está indisponível. Ver `feature-flags.md`.
