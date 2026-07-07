# Checklist Geral do Projeto

> **FEATURE 2026-06-19** — Logs estruturados (JSONL) com correlação cruzada — 1ª leva (ADR-049):
> Serilog + `Serilog.Sinks.File` + `CompactJsonFormatter` → `logs/backend-*.jsonl` e
> `logs/worker-*.jsonl` (rotação diária/retenção 14/teto 100MB; seção `LoggingFiles`). `ICorrelationContext`
> (AsyncLocal) + `CorrelationIdMiddleware` (valida/reutiliza/gera `X-Correlation-Id`, devolve no header) +
> `CorrelationJobFilter` (Hangfire: correlationId/JobName/JobRunId + `job.started/completed/failed`).
> `correlationId` no `ProblemDetails` → "Código de suporte" (Store/Admin via `ErrorState.supportCode`).
> `LogFields`/`LogEvents`/`ILogger.LogEvent`; sanitização (`SensitiveDataDestructuringPolicy` + `LogSanitizer`).
> Instrumentados: checkout/pagamento/webhook/frete/estoque/jobs. **Sem migration** (entidades já tinham
> `CorrelationId`). Deps `Serilog.Sinks.File` 5.0.0 + `Serilog.Formatting.Compact` 2.0.0. Unit 809 /
> Integration 304 / Admin 162 / Storefront 220. 2ª leva: e-mail/LGPD/flags/issues-alerts + jobs secundários.
> `docs/observability.md` (novo), `decisions.md` (ADR-049), `security.md`, `operations.md`, `worker.md`,
> `architecture.md`, `README.md`.
>
> **FEATURE 2026-06-18** — Validação de regras de negócio + flags efetivas + prontidão de venda V1
> (ADR-048): documento central `docs/business-rules.md` (regras com intuito/status/mensagens/risco/testes/
> bloqueia-venda) + `docs/e2e-flows.md` + `docs/testing/e2e-plan.md`. **Flags efetivas × planejadas**
> (`FeatureFlagCatalog.NotYetEffective`/`IsImplemented`; DTO `isImplemented`; `SetFeatureFlagCommand`
> rejeita planejada → `feature_not_implemented`; Admin mostra "Planejada" + toggle off). Tornadas
> **efetivas**: `Store.CheckoutEnabled`/`CartEnabled`/`MaintenanceModeEnabled` (barreira em
> `CreateOrderFromCartCommand`/`AddItemToCartCommand` → 409 `feature_disabled`; storefront `MaintenanceBanner`
> + bloqueio em checkout/cart/produto) e os **5 jobs** (skip por flag). **Janela de cancelamento do cliente**
> (só antes de `Shipped` → `order_already_shipped`; admin mantém regra própria). **`Order.UpdatedAt`**
> (migration `AddOrderUpdatedAt` **aplicada**; linhas antigas = `CreatedAt`). Unit 803 / Integration 300 /
> Admin 162 / Storefront 220 / Worker build ok. Roadmap (não bloqueia): webhook real, export LGPD do titular,
> telefone nullable, E2E Playwright. `docs/decisions.md` (ADR-048), `business-rules.md`, `e2e-flows.md`,
> `testing/e2e-plan.md`, `feature-flags.md`, `README.md`.
>
> **FEATURE 2026-06-18** — Exportação de dados no Admin CSV/XLSX (ADR-047): `AdminDataExportService` +
> `AdminExportQueries` (AsNoTracking + lookups em lote; LGPD: anonimizado mascarado, CPF só Administrator) +
> `CsvExportWriter`/`ClosedXmlExportWriter`; `AdminExportsController` (orders/customers/products) RBAC
> `Export*` (Auditor não); período obrigatório em pedidos + limites + `export_limit_exceeded`; auditoria
> `DataExported`. Admin: `ExportMenu`. **Sem migration** (usa AdminAuditLog). Dependência ClosedXML.
> `docs/decisions.md` (ADR-047), `exports.md`, `api.md`, `security.md`, `privacy.md`.
>
> **FEATURE 2026-06-18** — Feature Flags e Kill Switch Operacional (ADR-046): `FeatureFlag` persistida
> (catálogo `FeatureFlagCatalog` + defaults/bootstrap + `IFeatureFlagService` cache TTL 30s + default
> seguro). 3 kill switches integrados: **pagamento** (`Payments.Enabled`/`FastCheckoutEnabled` → 409
> `feature_disabled` em `CreatePaymentCommand`; Store esconde botão), **cotação de frete**
> (`Shipping.QuoteProviderEnabled`/`FallbackEstimatedQuoteEnabled` em `ResilientShippingService`),
> **envio automático** (`Shipping.AutomaticShipmentCreationEnabled` em `PaymentApprovalService` + Worker
> não insiste; issue informativa, não erro técnico). Demais flags (`Emails.*`/`Jobs.*`/`Store.*`)
> seedadas/preparadas. Flag crítica desligada → `OperationalAlert` `FeatureFlagDisabled` (auto-resolve ao
> religar). Tela Admin "Controles Operacionais"; bloco `operational` em `/store-settings/public` (só
> públicas); RBAC `ViewFeatureFlags`(Admin+Auditor)/`ManageFeatureFlags`(Admin); auditoria
> `FeatureFlagChanged`. Webhook fora da v1. Migration `AddFeatureFlags` **aplicada**.
> Unit 777 / Integration 290 / Admin 158 / Storefront 220. `docs/decisions.md` (ADR-046),
> `feature-flags.md`, `api.md`, `database.md`, `operations.md`, `security.md`, `payment.md`, `shipping.md`, `worker.md`.
>
> **FEATURE 2026-06-18** — LGPD: privacidade, exclusão de conta e anonimização básica (ADR-045):
> `DataPrivacyRequest` (solicitação do cliente + aprovação/rejeição do Admin) e **anonimização básica**
> idempotente/transacional (`Customer.IsAnonymized` ≠ soft delete; bloqueia login via `CanLogin` derivado;
> mascarra nome/e-mail/telefone/documento, anula senha/tokens, revoga marketing, remove
> endereços/carrinho/wishlist, encerra recuperação). **Preserva** pedidos/pagamentos/snapshots/auditoria.
> Cadastro exige aceite de Termos/Política (`acceptedTerms`) + marketing opt-in. Endpoints cliente
> (`/api/account/privacy*`) e admin (`/api/admin/data-privacy-requests*`); RBAC `ViewDataPrivacy`
> (Admin+Auditor) / `ManageDataPrivacy` (só Administrator). Páginas placeholder `/privacy` e `/terms`.
> Migration `AddDataPrivacy` **aplicada**. Unit 768 / Integration 285 / Admin 152 / Storefront 218.
> `docs/decisions.md` (ADR-045), `privacy.md`, `api.md`, `database.md`, `security.md`, `operations.md`.
>
> **FEATURE 2026-06-17** — Proteção contra erro humano e validações fortes (ADR-044): `Product` com
> concurrency token **`xmin`** (lost update → 409 `concurrency_conflict`); ajuste manual com
> `ExpectedCurrentStock` (→ `stock_conflict`), confirmação de **saída grande** ≥50%/zera
> (→ `stock_large_decrease_confirmation`) e `Idempotency-Key`; cancelamento/estorno **admin** exigem
> **motivo + digitar o número do pedido** (→ `confirmation_required`); preço/promocional **>0** e cupom
> percentual **1–100**; nota obrigatória ao resolver/ignorar **alerta crítico** (→ `note_required`);
> `BusinessRuleException.Code` → campo `code` no ProblemDetails. Admin: `DangerousActionDialog` reutilizável,
> `StockAdjustmentForm` com prévia atual→ajuste→final + bloqueio de negativo. Backend é a fonte final
> (sem bypass via API). Migration `AddProductConcurrencyToken` **aplicada** (sem schema change).
> Unit 753 / Integration 280 / Admin 152 / Storefront 213. `docs/decisions.md` (ADR-044), `api.md`,
> `database.md`, `security.md`, `operations.md`.
>
> **FEATURE 2026-06-17** — Job diário de consistência (backend, ADR-043): `DailyConsistencyCheckJob`
> + `IConsistencyCheckService` (orquestrador que **reusa** serviços idempotentes — resiliência/reserva/
> frete/estorno/issue/alerta — e detecta lacunas via `IConsistencyCheckQueries` read-only). Catch-all
> configurável (expira AwaitingPayment, libera reserva, retry frete/estorno, reconcilia) + detecções
> novas: reserva órfã (auto-fix), pedido terminal com pagamento aprovado, pagamento duplicado, reserva
> consumida sem movimento (**só detecta/alerta**, sem correção retroativa), `RequiresManualReview` parado,
> issue aberta sem alerta. Cada caso classificado (`ConsistencyAction`: NoOp/AutoFixed/IssueCreated/
> AlertCreated/RetryScheduled/ManualReviewRequired/Failed) + resumo logado (sem tabela). Idempotente
> (status guards + dedup issue/alerta + InventoryMovement.DedupKey), batch + isolamento por item,
> **DryRun**, `MaxAutoFixPerRun`, `Enabled` por config. Único tipo novo: `OperationalAlertType.ConsistencyAutoFixFailure`.
> **Sem migration, sem endpoint, sem UI** (Central de Alertas filtra por `Source="ConsistencyCheck"`).
> Unit 734 / Integration 276 / Admin 150 / Storefront 213. `docs/decisions.md` (ADR-043), `operations.md`,
> `worker.md`, `payment.md`, `shipping.md`, `architecture.md`, `security.md`.

> **FEATURE 2026-06-17** — Reconciliação Financeira / Fechamento (full-stack, ADR-042):
> agregados `FinancialReconciliationRun` (totais por período/provider) + `FinancialReconciliationItem`
> (só divergências); motor compara fonte interna (pagamentos) × externa (`IPaymentReconciliationProvider`,
> fake na v1) separando **bruto/líquido/taxa/estorno/diferença** (taxa ≠ erro; tolerância de centavos);
> classifica `AmountMismatch/StatusMismatch/MissingInProvider/MissingInternally/FeeMismatch/RefundMismatch/
> ChargebackDetected/ProviderPending/InternalPending/LateApproved/DuplicatePayment`; divergência crítica →
> `OperationalAlert`, impacto no pedido → `OrderOperationalIssue`; RBAC `View/ManageFinancialReconciliation`
> (Admin + Financeiro; **Auditor sem acesso**); execução manual e revisão auditadas; job diário
> `financial-reconciliation-daily` **desabilitado por config**; Mercado Pago real fora da v1 (arquitetura pronta).
> API `api/admin/financial-reconciliation` (runs/itens/review/ignore/resolve). Admin: tela Financeiro →
> Reconciliação (cards + filtros + detalhe + executar). Migration `AddFinancialReconciliation` **aplicada em
> dev**. Unit 725 / Integration 273 / Admin 150 / Storefront 213. `docs/decisions.md` (ADR-042), `payment.md`,
> `operations.md`, `database.md`, `api.md`, `security.md`, `worker.md`, `architecture.md`.

> **FEATURE 2026-06-16** — Central de Alertas Operacionais (full-stack, ADR-041):
> entidade `OperationalAlert` (20 tipos, Info/Warning/Critical, Open→Acknowledged→Resolved/Ignored) com
> **dedup por índice único parcial** sobre alertas ativos + **reopen com cooldown 120min** (configurável);
> job `detect-operational-alerts` (cron `*/15`) varre o banco e **espelha 1:1 toda `OrderOperationalIssue`
> aberta** (auto-resolve quando a issue fica terminal); `ResilienceExecutor` levanta `IntegrationCircuitOpen`,
> `JobFailureAlertFilter` (Hangfire) levanta `JobRepeatedFailure`; estoque baixo/zerado e falha de e-mail.
> RBAC: leitura `ViewOperationalAlerts` (Support/Finance/Logistics, **não** Auditor); ações
> `ManageOperationalAlerts` **só Administrator**; toda ação manual gera `AdminAuditLog`. API
> `api/admin/operational-alerts` (lista/summary/detalhe/acknowledge/resolve/ignore). Admin: Central + filtros +
> cartões + detalhe com ações + **card simples no Dashboard**. Migration `AddOperationalAlerts` **aplicada em
> dev**. Unit 707 / Integration 266 / Admin 147 / Storefront 213. `docs/decisions.md` (ADR-041), `operations.md`,
> `worker.md`, `security.md`, `api.md`, `database.md`, `architecture.md`.

> **FEATURE 2026-06-16** — Idempotência de checkout/pagamento + concorrência (full-stack, ADR-040):
> `IdempotencyRecord` (único `Scope,Key`) + `IIdempotencyService` + header `Idempotency-Key` (opcional, fallback
> forte); checkout não duplica pedido (replay devolve o existente, payload≠ → 409); pagamento com índice único
> parcial "1 ativo por pedido" + dedup; estoque protegido contra baixa dupla (guard + `InventoryMovement.DedupKey`
> único); e-mail `DedupeKey` único; `xmin` token em Payment; jobs `[DisableConcurrentExecution]`; `DbUpdateException`
> (23505) → 409. Migration `AddIdempotencyAndUniqueGuards` **aplicada em dev**. Front Store envia key por tentativa.
> Unit 698 / Integration 261 / Admin 143 / Storefront 213. `docs/decisions.md` (ADR-040), `worker.md`, `api.md`,
> `database.md`, `payment.md`.

> **FEATURE 2026-06-16** — Resiliência de integrações externas (full-stack, ADR-039):
> `Microsoft.Extensions.Http.Resilience` (Polly v8); `IResilienceExecutor` + pipelines por provider
> (`ExternalIntegrations`): timeout → retry (backoff+jitter, só transitórios) → circuit breaker.
> Frete checkout 3s + **fallback estimado** (`ShippingSnapshot.Source/Message`); criação de envio
> com timeout/backoff **sem fallback falso** (issue+Worker); pagamento com **idempotency key** +
> **reconciliação** (`PaymentReconciliationRequired` + job `reconcile-pending-payments`, timeout≠falha,
> nunca recobra); estorno timeout mantém `RefundPending`; e-mail timeout/retry + **dedup**
> (`EmailLog.DedupeKey`); storage decorator (não salva URL em falha); CEP retry + fallback manual.
> Migration `AddExternalResilience` **aplicada em dev**. Unit 693 / Integration 257 / Admin 143 /
> Storefront 213. `docs/decisions.md` (ADR-039), `shipping.md`, `payment.md`.

> **FEATURE 2026-06-16** — Delete lógico (full-stack, ADR-038): `ISoftDeletable`
> (`IsDeleted`/`DeletedAt`/`DeletedByAdminUserId`/`DeleteReason`) em Produto/Categoria/Cliente/Cupom,
> distinto de `IsActive`; `SoftDelete`/`Restore` com guardas (venda/cupom/login/checkout barram removidos);
> categoria não removível com produtos ativos; **sem Global Query Filter** (filtros explícitos via
> `SoftDeleteScope`); índices únicos **parciais** (`WHERE IsDeleted=false`) p/ reuso de SKU/slug/e-mail/code +
> restore bloqueia 409 em conflito; RBAC `Delete*` só Administrator; auditoria em delete/restore. API:
> `DELETE`+`POST .../restore` (4 recursos), `GET .../admin?status=`, `status` em customers/coupons. Front:
> filtro Removidos + badge + Remover/Restaurar (por permissão) + modal; Store oculta/404/bloqueia carrinho/cupom.
> Migration `AddSoftDelete` **aplicada em dev**. Unit 680 / Integration 257 / Admin 143 / Storefront 211.
> `docs/decisions.md` (ADR-038), `database.md`, `api.md`, `security.md`.

> **FEATURE 2026-06-09** — Hardening de segurança (full-stack, ADR-033): rate limiting nativo
> por IP (login cliente/admin, reset/reenvio, cart-recover) com 429+Retry-After; lockout
> brute-force só admin (`AdminUser`) + anti-timing (`VerifyDummy`); `AdminAccessLog` append-only
> (login ok/falho/inativo/bloqueado + 401/403 em `/api/admin/*`, e-mail mascarado) com endpoint
> `GET /api/admin/access-logs` (`ViewAuditLog`); security headers + CSP + HSTS condicional + corpo
> 1 MB; CSRF avaliado (Bearer-only, sem cookies) e XSS revisado; front trata 429. Migrations
> `AddAbandonedCartRecovery` + `AddAdminAccessLogAndLockout` **aplicadas em dev**. Unit 624 /
> Integration 244 / Storefront +1. `docs/security.md`, ADR-033.

> **FEATURE 2026-06-08** — Recuperação de carrinho abandonado (full-stack, ADR-032):
> `AbandonedCartRecovery` (agregado próprio, token hasheado/expira em 7d), Worker
> `abandoned-cart-recovery` (30 min), read-model de elegibilidade, `Cart.UpdatedAt`+`Touch`,
> `Customer.AcceptsMarketingEmails` (opt-in/LGPD), template `customer.cart.abandoned`,
> endpoint público `/api/store/cart/recover` (404 inválido/410 expirado), rota storefront
> `/cart/recover`, conversão marcada no checkout. Migration `AddAbandonedCartRecovery`
> (não aplicada). Unit 615 / Integration 237 / Storefront +4. `docs/abandoned-cart.md`, ADR-032.

> **FEATURE 2026-06-07** — Histórico de movimentação de estoque: `InventoryMovement`
> (livro-razão imutável, saldos físico/reservado/disponível before/after),
> `IInventoryMovementService` (ponto único), registro automático em
> produto/ajuste/reservas/cancelamento/reembolso, ajuste manual exige motivo.
> Endpoints `/api/inventory-movements` (+por produto). Unit 526 / Integration 187.
> `docs/INVENTORY-MOVEMENTS.md`, ADR-029.

> **FEATURE 2026-06-06** — Dashboard executivo: `GET /api/dashboard` (endpoint único,
> agregação 100% no banco) com KPIs+comparativo, receita por dia/mês, pedidos por
> status, top produtos/categorias/clientes, pagamentos, estoque, cupons. Unit 516 /
> Integration 178. `docs/DASHBOARD.md`, ADR-028.

> **FEATURE 2026-06-06** — Reserva de estoque concorrente: `InventoryReservation`
> (físico/reservado/disponível), lock pessimista no fechamento do pedido, consumo
> no pagamento, expiração via Hangfire, DTOs com reserved/available. Resolve o
> "último item" sem oversell. Unit 513 / Integration 174. `docs/INVENTORY.md`, ADR-027.

> **FEATURE 2026-06-06** — Módulo de Notas Fiscais (NF-e): agregado `OrderInvoice`
> (1/pedido, upload PDF/XML em R2, exclusão lógica), status `AwaitingInvoice`/
> `InvoiceIssued`, timeline + e-mails, `/api/invoices` (CRUD admin) +
> `/api/orders/{id}/invoice`. Unit 506 / Integration 169 verdes. ADR-026.

> **FEATURE 2026-06-06** — Carrinho + wishlist anônimos e persistentes + merge no
> login: `POST /api/wishlist/merge`, `POST /api/carts/sync` (qtd = máximo),
> `PUT /api/carts/items` (replace). Estratégia UNIÃO (nunca perde, sem duplicar).
> Unit 491 / Integration 161 verdes. ADR-025.

> **FEATURE 2026-06-06** — Wishlist (favoritos): agregado `CustomerWishlistItem`
> (índice único `CustomerId+ProductId`, migração `AddCustomerWishlist`), casos de
> uso Add/Remove/Toggle/List/ListIds/Exists, `IsFavorite` nas listagens de produto
> (sem N+1), endpoints `/api/wishlist`. Unit 485 / Integration 157 verdes. Ver
> `docs/api.md` e `docs/decisions.md` (ADR-024).

> **FEATURE 2026-06-04** — Logo e banner da home geridos na tela de Identidade
> da Loja, via Cloudflare R2 (`IFileStorageProvider`). Endpoints
> `POST/DELETE /api/store-settings/{logo|home-hero}` + `GET /public`. Unit 475 /
> Integration 149. Ver `docs/STORAGE.md` e `docs/api.md`.

> **HOTFIX 2026-06-03** — Telefone de cliente agora é celular BR obrigatório
> (`Customer.SetPhone` + validators; admin seed ajustado). E-mail de confirmação
> ganhou botão/link com fallback relativo. Unit 471 / Integration 142 verdes.
> Ver `docs/KNOWN-ISSUES.md` (KI-002).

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

---

## BUGFIX SPRINT pós-QA manual (2026-05-28)

> Status global: **CONCLUÍDA (2026-05-28)** — QA manual reportou 6 bugs (categoria↔produtos, autocomplete SKU, confirmar senha checkout, desconto cupom, "atualizar status" do cliente, pagamento aprovado→pedido Paid). Todos corrigidos com cobertura por testes. Build verde, 364 unit + 108 integration tests verdes no backend (472 total). Frontend storefront 143/143 + admin 58/58 = 201 verdes. Detalhes completos em `99-PROGRESSO.md`.

- [x] Bug 1 — desativar/ativar categoria propaga para produtos da categoria (handlers transacionais + invalidate de cache no admin + 5 testes)
- [x] Bug 2 — endpoint `GET /api/products/skus/search` (AdminOnly) + `SkuAutocompleteInput` no admin (combobox ARIA com debounce + 5 testes)
- [x] Bug 3 — `confirmPassword` no `guestCheckoutSchema` + campo no `CheckoutPage` + 4 testes de schema
- [x] Bug 4 — testes de cupom (percent, fixed, fixed > subtotal, fixed == subtotal, 100%, rounding) + clamp defensivo no `CartSummary` + rótulo corrigido no `CouponInput`
- [x] Bug 5 — botão "Atualizar status" removido do `CheckoutSuccessPage` (polling automático mantido) + teste de não-presença
- [x] Bug 6 — `CreatePaymentCommandHandler` chama `order.MarkAsPaid()` após `payment.Approve()` (CreditCard síncrono) + 3 testes (aprovado, recusado, Pix-pending)
- [x] Validação final: `dotnet build` + `dotnet test` + `npm test/lint/build` nos 2 frontends — tudo verde

---

## BUGFIX SPRINT 2 — SKU, Cupons, Reset Password (2026-05-29)

> Status global: **CONCLUÍDA (2026-05-29)** — 4 bugs corrigidos. Backend: 373 unit + 117 integration = 490 verdes. Frontend storefront 149/149 + admin 64/64 = 213 verdes. Detalhes completos em `99-PROGRESSO.md`.

- [x] Bug 1 — SKU dropdown rico: endpoint `GET /api/products/skus` paginado com `{ productId, sku, productName, isActive }`; componente `SkuCombobox` reutilizável com loading/vazio/erro/ARIA combobox; substitui o `SkuAutocompleteInput` legado
- [x] Bug 2 — SKU editável: `Product.ChangeSku`; `UpdateProductCommand` valida unicidade (permite manter o atual); frontend usa `SkuCombobox` no edit com `selfSku`
- [x] Bug 3 — Coluna Tipo: `CouponType` migrado para string union (`Percentage`/`FixedAmount`); coluna Tipo com badge (Percentual/Valor Fixo); valor formatado por tipo (`10%` ou `R$ 25,00`)
- [x] Bug 4 — Reset password: `Customer.RequestPasswordReset`/`ResetPassword`; `ForgotPasswordCommand`/`ResetPasswordCommand`; 2 endpoints; template seed; migration `AddCustomerPasswordReset`; telas `/forgot-password` + `/reset-password` em ambos os apps; link no LoginForm
- [x] Validação final: backend build + test verdes, storefront + admin lint/test/build verdes

---

## BUGFIX SPRINT 3 — Cancelamento aciona reembolso automático (2026-05-30)

> Status global: **CONCLUÍDA (2026-05-30)** — nova regra: cancelar pedido reembolsa pagamento aprovado automaticamente, idempotente, fonte única (`OrderCancellationService`). Backend 380 unit + 120 integration = 500 verdes; frontend 213 verdes. Detalhes em `99-PROGRESSO.md`.

- [x] `IOrderCancellationService` + `OrderCancellationService` (single source of truth da regra)
- [x] `CancelOrderCommandHandler` refatorado para delegar ao serviço
- [x] `ChangeOrderStatusCommandHandler` delega ao serviço quando `NewStatus=Canceled`
- [x] `Order.AllowedTransitions[Paid]` ganha `Canceled` (regra de negócio nova)
- [x] Idempotência por filtro de status + transições do domínio + UnitOfWork atômico
- [x] Logs informativos: `"Order {OrderId} cancelled. Payment {PaymentId} automatically refunded."`
- [x] 7 testes unit (`OrderCancellationServiceTests`) + 3 integration cobrindo todos os cenários da spec
- [x] Frontend: `useCancelOrder` (admin + storefront) e `useChangeOrderStatus` (admin) invalidam `payments.all`

---

## BUGFIX SPRINT 4 — Refund vai para Cancelled + Modais (2026-05-31)

> Status global: **CONCLUÍDA (2026-05-31)** — `Order.Status = Refunded` proibido em todos os fluxos; Refunded é exclusivo de Payment. Modais de confirmação padronizados nos 3 fluxos (cliente cancel, admin cancel, admin refund). Backend 382 unit + 120 integration = 502 verdes; frontend 222 verdes. Detalhes em `99-PROGRESSO.md`.

- [x] `Order.AllowedTransitions`: Paid→Refunded e Delivered→Refunded removidas; Delivered virou terminal
- [x] `Order.Refund()`, `OrderRefundedDomainEvent`, `OrderRefundedEmailHandler` removidos do domínio/aplicação
- [x] `OrderStatusHistoryRecorder` deixou de implementar `IDomainEventHandler<OrderRefundedDomainEvent>`
- [x] `IOrderCancellationService.CancelWithAutoRefundAsync` ganhou parâmetro `restockItems` (default false; admin refund passa true/false)
- [x] `RefundOrderCommandHandler` refatorado para delegar ao serviço (pré-checks mantidos)
- [x] `ChangeOrderStatusCommandHandler`: case Refunded removido + `ValidationException` explícita
- [x] `CommercialSummaryService`: linha "Reembolsados" virou "Cancelados"
- [x] Storefront/admin: 3 modais (cliente cancel, admin cancel, admin refund) com texto + botões padronizados — reusando `Dialog` do DS, sem criar componente novo
- [x] Frontend admin: `allowedNextStatuses` sem entradas para Refunded
- [x] Testes backend: 2 unit novos (idempotência + invariante de status) + ajustes nos testes existentes
- [x] Testes frontend: 9 RTL novos cobrindo abertura, fechamento sem ação e confirmação dos 3 modais
- [x] Validação final: backend 502 verdes; storefront 152/152 + admin 70/70 = 222 verdes; lint + build OK em ambos

---

## SPRINT E-MAIL — Resend + EmailLog + envio assíncrono via Hangfire (2026-05-29)

> Status global: **CONCLUÍDA (2026-05-29)** — envio real via Resend (Fake em Dev), histórico `EmailLogs`, processamento assíncrono no Worker. Backend 400 unit + 124 integration = 524 verdes; Worker compila. ADR-021 + `docs/EMAILS.md`. Chave do Resend só por env/secret.

- [x] Abstrações `IEmailDispatcher`, `IEmailProvider`, `IEmailLogRepository`, `IEmailTemplateRenderer`
- [x] Domain `EmailLog` (Pending/Sent/Failed, ProviderMessageId, RetryCount, CorrelationId, PayloadJson) + `EmailStatus`
- [x] `EmailOptions`/`EmailResendOptions` + `EmailOptionsValidator` (`ValidateOnStart`: Resend sem ApiKey falha no boot)
- [x] `FakeEmailProvider` (default Dev) + `ResendEmailProvider` (HttpClientFactory, POST /emails, Bearer, não loga ApiKey/HTML)
- [x] `HangfireEmailDispatcher` (cria Pending + enfileira) + `SendEmailJob` `[Queue("emails")]` (retry 5xx/rede; 4xx permanente)
- [x] `EmailLogRepository` + `EmailLogConfiguration` + DbSet + migration `AddEmailLogs`
- [x] Call-sites migrados para `IEmailDispatcher` (Register, ResendConfirmation, ForgotPassword, OrderEmailHandlers, reports)
- [x] `OrderCanceledEmailHandler` + templates seed `customer.order.cancelled`, `admin.order.cancelled`, `admin.order.refunded`
- [x] API com cliente Hangfire (enfileira); Worker processa filas `emails`+`default`
- [x] Bugfix: `OrderRepository.GetByIdAsync` usa `FindAsync` (corrige `customer.order.created` que nunca era enviado)
- [x] Removidos `IEmailSender`/`FakeEmailSender`/`SmtpEmailSender` + pacote MailKit (some warning de vuln)
- [x] Testes: 6 arquivos unit novos + `EmailLogsIntegrationTests`; segredo nunca versionado (`.env.example` com placeholder)
- [x] Validação frontend (sem mudança de UI): admin-panel lint OK + 70/70 + build OK; storefront lint OK + 152/152 + build OK

---

## SPRINT TEMPLATES HTML WHITE-LABEL (2026-06-02)

> Status global: **CONCLUÍDA (2026-06-02)** — e-mails viram HTML profissional, responsivo e white-label (sem marca fixa), sobre a infra da ADR-021. Backend 430 unit + 124 integration = 554 verdes; Worker compila; frontend intocado (admin 70/70, storefront 152/152, ambos lint+build OK). ADR-022 + `docs/EMAILS.md`. Previews em `docs/email-previews/`.

- [x] `EmailLayout` mestre: tabelas + CSS inline, 600px, header (logo opcional/nome) + card + rodapé; Gmail/Outlook/Apple Mail/mobile; sem imagens externas
- [x] `IHtmlEmailComposer`/`HtmlEmailComposer`: escaping anti-XSS, raw p/ `*Html`, slots `{{...}}` (whitelist), condicionais `{{#if}}`/`{{#unless}}`
- [x] `StoreBrandingOptions` (seção `Branding`, Options Pattern): fallbacks neutros (`Sua Loja`/`#2563eb`/`#0f172a`), cores hex e URLs `http(s)` saneadas
- [x] Seed reescrito com fragmentos ricos (título, card, CTA, barra de status, código) + upgrade idempotente seguro (preserva edições do operador)
- [x] Relatórios admin: estoque baixo → tabela HTML (destaque por nível); resumo comercial → dashboard de cards + tabela de produtos + empty state
- [x] `SendEmailJob` compõe HTML via composer; texto-plano com cabeçalho/rodapé de marca
- [x] Config `Branding` em appsettings (API + Worker) e `.env.example`; refs de marca fixa ("Lotus") removidas (white-label)
- [x] Testes: `HtmlEmailComposerTests` (XSS/escaping, raw, condicionais, slots, fallback/custom, todos os templates limpos) + `EmailPreviewGenerator`
- [x] Docs: ADR-022, `docs/EMAILS.md` (layout + branding + como customizar), README, progresso

---

## PRÓXIMO PASSO — Identidade da loja editável pelo admin (2026-06-02)

> Status global: **CONCLUÍDA (2026-06-02)** — marca white-label agora persistida e editável em runtime (tela *Identidade da loja*), com e-mails lendo a marca efetiva do banco (DB > env > defaults). Backend 442 unit + integração verde; admin-panel 73/73, lint+build OK. ADR-022 (nota de atualização).

- [x] Domain `StoreSettings` (singleton; valida cor hex / URL http(s))
- [x] Persistência: `StoreSettingsConfiguration` + DbSet + `StoreSettingsRepository` + migração `AddStoreSettings`
- [x] Application CQRS: `GetStoreSettingsQuery`, `UpdateStoreSettingsCommand` (+validator), `StoreSettingsDto`, `IStoreBrandingProvider`
- [x] `StoreBrandingProvider` (DB sobreposto aos defaults de ambiente); `HtmlEmailComposer` recebe marca por parâmetro; `SendEmailJob` resolve no envio
- [x] API `GET/PUT /api/store-settings` (AdminOnly)
- [x] Admin-panel: feature `settings` + `StoreSettingsForm` + página + rota `/settings` + nav + teste
- [x] Testes: `StoreSettingsTests`, `StoreBrandingProviderTests`, `StoreSettingsEndpointsTests`, `StoreSettingsForm.test`
- [x] Docs: ADR-022 (atualização), `docs/EMAILS.md` (precedência DB>env>defaults), README, progresso

---

## PRÓXIMO PASSO — Envio de e-mail de teste dinâmico (2026-06-02)

> Status global: **CONCLUÍDA (2026-06-02)** — admin dispara um template real para um cliente real (modelo de exemplo + pipeline real). Backend 442 unit + integração verde (EmailTemplatesEndpointsTests 5/5); admin-panel 75/75, lint+build OK.

- [x] Application: `ListEmailTemplatesQuery`, `SendTestEmailCommand` (+validator, modelo de exemplo via `CommercialSummaryHtml`), DTOs `EmailTemplateSummaryDto`/`SendTestEmailResultDto`
- [x] API: `EmailTemplatesController` — `GET /api/email-templates`, `POST /api/email-templates/test-send` (AdminOnly); 404 p/ template/cliente inexistente
- [x] Admin-panel: feature `emails` + `TestEmailModal` (dropdown template + busca/seleção de cliente + disparar) + botão na tela Identidade
- [x] Testes: `EmailTemplatesEndpointsTests` (integração) + `TestEmailModal.test` (front)
- [x] Docs: `docs/EMAILS.md` (seção "Envio de teste"), progresso, checklists

---

## HOTFIX — Confirmação de e-mail, checkout e e-mails (2026-06-02) — CONCLUÍDO

> Backend 449 unit + 132 integração; storefront 159; admin 75. Build/lint/test verdes. ADR/docs: authentication.md, EMAILS.md.

- [x] Fase 1 — Menu admin: Categorias antes de Produtos (nav + atalhos do Dashboard)
- [x] Fase 2 — Política de confirmação: login não bloqueia mais; `Customer.CreatedAt`+`EmailConfirmationSentAt` (migração); `IsPurchaseBlocked(30d)`; checkout 403 `purchase_blocked`; reenvio com cooldown 429 `resend_cooldown`; `AuthSessionResponse`/`/me` expõem `emailConfirmed`+`purchaseBlocked`
- [x] Fase 3 — Máscara telefone: confirmada `(11) 99999-9999` (já aplicada/persistindo dígitos); corrigido display inicial do perfil; testes
- [x] Fase 4 — Storefront: `/verify-email`, banner global (aviso/bloqueio), bloqueio de checkout >30d com ações, reenvio com cooldown; testes (banner, verify)
- [x] Fase 5 — E-mails de pedido ricos: `OrderEmailModel`+`OrderEmailHtml` (itens, endereço, totais, data, qtd); templates cliente + admin nova venda; upgrade seguro do seed (UpdatedAt==CreatedAt)
- [x] Fase 6 — Docs (authentication, EMAILS) + validação final

---

## HOTFIX — Confirmação (botão/banner), endereços e regra 30d (2026-06-03) — CONCLUÍDO

> Backend 454 unit + 137 integração; storefront 162; admin 75. Build/lint/test verdes.

- [x] A — E-mail de confirmação com botão "Confirmar meu e-mail" → /verify-email?email= + texto explícito; customerEmail no modelo
- [x] B — Banner dispara código + redirect + toast; reenviar com cooldown; VerifyEmailPage aceita ?email= sem sessão
- [x] C — Regra dos 30 dias validada ao vivo (login purchaseBlocked + checkout 403 purchase_blocked); documentada
- [x] D — Endereços: domínio UpdateAddress/RemoveAddress(promove principal); PUT/DELETE; storefront + admin com modal de confirmação
- [x] E — Testes: CustomerAddressTests, integração endereços, storefront AddressesPage editar/excluir/modal
- [x] F/G — Docs (authentication, api) + validação final

---

## FEATURE — Cloudflare R2 + imagens de produto (2026-06-03) — CONCLUÍDA

> Backend 467 unit + 141 integração; admin 79; storefront 164. Build/lint/test verdes. ADR-023; docs/STORAGE.md.

- [x] Arquitetura — `IFileStorageProvider` (key-based) + `IImageProcessor` + `StorageKeys`
- [x] Providers — Local, S3Compatible (base), CloudflareR2, AzureBlob (refatorado); registro por `Storage:Provider`
- [x] Otimização — ImageSharp WebP (1600px) + thumbnail (400px); pacote fixado em 3.1.11 (sem advisory)
- [x] Domínio — `ProductImage` agregado por `Product` (AddImage/SetMainImage/RemoveImage); 1ª imagem vira principal
- [x] EF/Migração — `ProductImageConfiguration` + `AddProductImages`; repo com `Include(Images)`
- [x] Application — Add/SetMain/Remove commands + ListProductImages query; `ProductDto.Images`, `ProductSummaryDto.MainImageUrl`
- [x] API — `POST/GET/PATCH main/DELETE` em `/api/products/{id}/images`; validação tipo/tamanho/vazio; `MaxUploadSizeMb`
- [x] Config — appsettings (R2 vazio), Dev=Local (serve `/uploads`), Prod=CloudflareR2; `.env.example`; sem secrets no código
- [x] Frontend admin — seção "Imagens do produto" (upload drag/drop, preview, lista, principal, remover c/ confirmação, toasts)
- [x] Frontend storefront — imagens reais com fallback em card/grid/detalhe (galeria) + carrinho
- [x] Testes — unit (domínio, StorageKeys, validators, handlers), integração (upload/list/main/delete), admin + storefront
- [x] Docs — docs/STORAGE.md, ADR-023, README, api.md, cloud-azure.md

## Resiliência Operacional e Estados Inválidos (ADR-034/035/036)

> Pagamento atrasado não reabre pedido; `OrderOperationalIssue` + estorno automático + máquina de estados endurecida + idempotência de webhook + agregado `Shipment`. Build/testes verdes: 657 unit + 244 integração + 142 frontend admin. Migration `AddOperationalResilience` aplicada em dev.

- [x] Domínio — status novos de pedido/pagamento, agregados `OrderOperationalIssue`/`Shipment`/`ProcessedExternalEvent`, enums, `CanTransitionTo`
- [x] Aprovação unificada — `IPaymentApprovalService` (checkout-cartão/simulate/webhook); corrige oversell do cartão (KI-005)
- [x] Estorno resiliente — `IPaymentRefundService` (Begin/Confirm/Fail); `IPaymentGateway.RefundAsync`
- [x] Frete — `IShipmentService` + `IShippingProvider` (fake configurável); criação resiliente (falha não cancela pedido)
- [x] Issues — `IOperationalIssueService` (dedup) + comandos resolve/ignore/retry + queries + RBAC `View/ManageOperationalIssues`
- [x] Idempotência — `IIdempotencyGuard` + `ProcessedExternalEvent` (provider+eventId único)
- [x] API — `OperationalIssuesController` + `PaymentWebhookController` (feature flag)
- [x] Worker — expirar pedidos, retry frete, retry estorno, detectar presos (`IResilienceMaintenanceService`)
- [x] Frontend admin — feature `operational-issues` (lista/filtros/detalhe/ações, estados, gating) + nav + rota
- [x] Testes — domínio (transições, agregados), aplicação (cenários de aprovação tardia/estorno/idempotência), integração (244 verdes), frontend
- [x] Docs — ADR-034/035/036, docs/operations.md, KNOWN-ISSUES (KI-004/005), PROGRESSO, este checklist

## Snapshots e Versionamento Histórico no Pedido (ADR-037)

> Pedido como documento histórico: congela produto/preço/SKU/imagem/cliente/endereço/cupom/frete/pagamento da compra. Build/testes verdes: 665 unit + 244 integração + 142 admin + 211 storefront. Migration `AddOrderHistoricalSnapshots` aplicada em dev (com backfill).

- [x] Domínio — `OrderItem` rico (SKU/imagem/categoria/OriginalUnitPrice/PriceSource/LineTotal; promo derivado), VOs `CustomerSnapshot`/`CouponSnapshot`/`ShippingSnapshot`/`OrderAddressSnapshot`, enum `PriceSource`, `Customer.Document/Type`
- [x] Pagamento — `Payment` Provider/Installments/CardBrand/CardLast4 (sem PAN/CVV)
- [x] EF — owned snapshots + migração das colunas de endereço; cada Money owned é instância distinta (helper `Copy`)
- [x] Migration + backfill — preços derivados; produto/cliente/cupom do estado atual com fallback documentado; aplicada em dev
- [x] Checkout — `Order.Create` recebe categoria/ETA; `IShippingService` retorna `ShippingCalculation`
- [x] DTOs/E-mails — `OrderDto` expõe customer/coupon/shipping/recipient + item rico; e-mails usam snapshot do cliente
- [x] Frontend admin — detalhe exibe SKU/imagem/preço pago (original riscado)/cupom/frete/cliente/destinatário + link "cadastro atual"
- [x] Frontend storefront — "meus pedidos" exibe produto/preço/endereço/frete da compra
- [x] Testes — domínio (snapshot + imutabilidade após mudança de produto), pagamento (sem dado sensível), integração (244), frontend
- [x] Docs — ADR-037, database.md, api.md, PROGRESSO, este checklist

## Integração Melhor Envio (ADR-054)

> Provider logístico real (cotação + etiqueta + rastreio + cancelamento) plugado nas abstrações de frete, atrás da flag `Shipping.MelhorEnvioEnabled` (default ON). Docs em `docs/melhor-envio/`. Testes: 886 unit + 320 integração + 170 admin + 237 storefront verdes. Migration `AddMelhorEnvioCredential` aplicada.

- [x] Config — `MelhorEnvioOptions` (Options Pattern, secrets por env var) + flag no catálogo + appsettings sandbox
- [x] Cripto — `ISecretProtector`/`AesGcmSecretProtector` (AES-256-GCM) no namespace `Services/Vault`
- [x] OAuth — `MelhorEnvioCredential` (tokens cifrados, conta única) + repo/EF + migration; `MelhorEnvioAuthService` (state assinado, exchange, refresh-ahead, disconnect); `MelhorEnvioController` (RBAC + callback anônimo)
- [x] Cotação — `MelhorEnvioClient.CalculateAsync` + `MelhorEnvioShippingService` + `ShippingServiceSelector` por dentro do `ResilientShippingService`
- [x] Etiqueta — `MelhorEnvioShippingProvider` (cart→checkout→generate; cancel) + `ShippingProviderSelector`; job diário de refresh no Worker
- [x] RBAC — `ViewIntegrations`/`ManageIntegrations` (só Administrator na v1)
- [x] Frontend admin — feature `integrations/melhor-envio` + tela (status/conectar/desconectar/ambiente) + nav + rota
- [x] Frontend storefront — `ShippingPreview` exibe transportadora/serviço
- [x] Testes — unit (cripto/entidade/auth/cotação/selector/provider), integração (controller/RBAC/state + happy-path OAuth com stub), frontend (página admin + display)
- [x] Docs — ADR-054, docs/melhor-envio/ (PLANO/EXECUTADO/MELHORIAS-FUTURAS), PROGRESSO, este checklist
