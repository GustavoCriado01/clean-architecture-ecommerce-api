# Progresso do Projeto

Este arquivo deve ser atualizado sempre que uma sessão do Claude Code terminar ou quando os créditos acabarem.

Objetivo: permitir continuar exatamente de onde parou.

## AJUSTE 2026-06-30 — RBAC: "Controles Operacionais" só Administrator

- `ViewFeatureFlags` deixou de ser concedida ao Auditor — agora é **exclusiva do Administrator**
  (View e Manage). A tela "Controles Operacionais" (Feature Flags) some para o Auditor; ele mantém
  Auditoria + Privacidade/LGPD. Ver emenda na ADR-046.
- **Alertas Operacionais** (`ViewOperationalAlerts`) **inalterado** — Financeiro/Support/Logística
  seguem vendo em leitura (faz sentido p/ o Financeiro: alertas de pagamento/estorno).
- Backend (fonte da verdade): `RolePermissions.cs` + comentário em `Permission.cs` + testes
  (`OnlyAdministrator_HasViewFeatureFlags`). Espelho frontend: `permissions.ts` + testes
  (`permissions`/`adminNav`/`AdminShell`). Backend 12/12 RBAC verdes; frontend 20/20 nos afetados.

## EPIC 2026-06-26 — Vitrine profissional + conteúdo editável (branch feat/ui-redesign)

Epic full-stack em 6 fases (plano aprovado). Layout no padrão PME-BR + conteúdo da vitrine editável
pelo admin. Fase 1 (storefront-only) concluída; ver `ecommerce-frontend/99-PROGRESSO-FRONTEND.md`.

### Fase 6 — Avaliações de produto — CONCLUÍDA (ADR-053) — EPIC COMPLETO
- **Domain** `Store.Domain/Reviews`: `ProductReview` (1/par produto+cliente; nota 1..5; nome snapshot;
  AdminReply; flags AdminLoved/AdminResolved) + `ProductReviewReaction` ("amei" do cliente, contagem
  derivada). Repo+configs+DbSets; migration **`AddProductReviews`** aplicada.
- **App:** CreateReview/ToggleLove (cliente), Reply/Moderate/Delete (admin), queries GetProductReviews
  (público, com média/contagem/lovedByMe/mine), GetTopRated (admin), GetRecentReviews (fila admin).
  `ProductSummaryDto` ganhou RatingAverage/RatingCount preenchidos em lote no `ProductFavoriteMapper`.
- **API:** `ReviewsController` (público/cliente: GET/POST/love), `AdminReviewsController` (fila, top-rated,
  reply, moderate, delete). RBAC `ViewReviews`/`ManageReviews` (Administrator+Support).
- **Verificado ao vivo:** criar review → média 5/1 no público; top-rated resolve nome+imagem.
- **Frontend storefront:** `StarRating`, estrelas no card, `ReviewsSection` na PDP (média, lista, form
  p/ logado, amei). **Admin:** menu "Avaliações" + tela `/reviews` (responder/amei/resolvido/excluir) +
  card "mais bem avaliados" no Dashboard. **856 unit (+7) / 236 storefront / 167 admin verdes.**

### Fase 5 — Newsletter + cupom de boas-vindas — CONCLUÍDA (ADR-052)
- **Domain** `NewsletterSubscriber` (e-mail único; `WelcomeCouponCode`); repo+config+DbSet; migration
  **`AddNewsletter`** aplicada. `SubscribeNewsletterCommand` público idempotente: 1ª vez emite cupom real
  (`Coupon` Percentage 10%, MaxUses 1, 30 dias, código `BEMVINDO####` único) e devolve o código;
  reinscrição devolve o mesmo (AlreadySubscribed). `POST /api/newsletter` (AllowAnonymous).
- **Verificado ao vivo:** subscribe → BEMVINDOZXQY; re-subscribe → mesmo código, alreadySubscribed=true.
- **Storefront:** `NewsletterSignup` no rodapé do `StoreShell` (mostra o cupom no sucesso). 849 unit (+5).
- E-mail de confirmação e tela admin de inscritos ficam como follow-up (repo já tem `CountAsync`).

### Fase 4 — SEO editável por página — CONCLUÍDA (ADR-051)
- **Domain** `Store.Domain/Seo`: `SeoSetting` (coleção keyed por `PageKey`; catálogo `SeoPages`
  home|catalog|product; índice único; Title/Description/OgImageUrl validados). OG image = URL (sem upload).
- **App/Infra:** `ISeoSettingRepository`+impl, EF config, DbSet, migration **`AddSeoSettings`** aplicada.
  `GetSeoSettingsQuery` (todas as páginas, vazias quando não editadas) + `UpsertSeoSettingCommand`
  (PageKey vem da rota — opcional no corpo). `SeoController`: `/seo/public`, `/seo`, `PUT /seo/{key}`.
- **RBAC** `ManageSeo` (Administrator). Auditoria reusa `SettingsUpdated`+`AuditedEntityType.SeoSetting`.
- **Verificado ao vivo:** `PUT /seo/home` → reflete em `/seo/public`.
- **Storefront:** `PageMeta` usa metadata NATIVA do React 19 (sem libs); aplicado em Home/Catálogo/PDP
  com cascata prop→admin→defaults (PDP usa nome/descrição/imagem do produto). 844 unit (+6).
- **Admin:** menu "SEO" (`Globe`) + tela `/seo` (form por página). Storefront 236 / admin 167 verdes.

### Fase 3 — Módulo Promoções (banners + curadoria + modal) — CONCLUÍDA (ADR-050)
- **Domain** `Store.Domain/Promotions`: `StorefrontBanner` (Hero|PromoStrip|Modal; imagem por upload;
  janela StartsAt/EndsAt; ModalDelaySeconds; invariantes link/janela; `IsActiveAt`) + `FeaturedProduct`
  (curadoria Offers|Featured; índice único (Section,ProductId); `Reorder`).
- **App/Infra:** `IPromotionRepository`+`PromotionRepository`; EF configs; DbSets; migration
  **`AddStorefrontPromotions`** criada e **aplicada**. Commands (criar/editar/excluir banner, upload de
  imagem reusando storage/imageprocessor, `SetFeaturedProducts` por reconciliação) + queries (admin lista/
  detalhe; público banners agrupados; seções resolvidas em `ProductSummaryDto` via `ProductFavoriteMapper`).
  Novo `IProductRepository.GetByIdsAsync`.
- **API** `PromotionsController`: público `/promotions/public` e `/public/featured`; admin CRUD+upload+featured.
- **RBAC** `ViewPromotions`/`ManagePromotions` (só Administrator v1). Auditoria Promotion* +
  `AuditedEntityType.Promotion`.
- **Verificado ao vivo:** login admin → POST banner → aparece em `/promotions/public` (hero).
- **Testes:** 838 unit (+11 StorefrontBanner). Frontend storefront 236 / admin 167 verdes.
- **Frontend storefront:** `features/promotions` + `HeroCarousel` (embla) + `PromoModal` + Home consome
  com fallback (hero/faixas/seções/modal). **Admin:** menu+tela `/promotions` (banners CRUD+upload+curadoria).

### Fase 2 — Identidade editável (faixa de aviso + parcelamento) — CONCLUÍDA
- **Domain:** `StoreSettings` ganhou campos da vitrine — `AnnouncementEnabled`/`AnnouncementText` +
  parcelamento `MaxInterestFreeInstallments` (1..12), `ShowPixPrice`, `PixDiscountPercent` (0..100) — e o
  método `ConfigureStorefront(...)` que protege as invariantes (DomainException fora de faixa).
- **App:** `UpdateStoreSettingsCommand` (campos achatados + validação FluentValidation) chama
  `ConfigureStorefront`; `StorefrontContentDto` no `StoreSettingsDto` e no `PublicStoreSettingsDto`;
  `StoreSettingsMapping.ToStorefront` usa defaults quando não há linha (singleton ausente).
- **Infra:** `StoreSettingsConfiguration` com `HasDefaultValue` nas colunas novas. Migration
  **`20260626175515_AddStorefrontIdentityContent`** criada e **aplicada** no banco local
  (`dotnet ef database update`).
- **Testes:** 827 unit verdes (+6 de `ConfigureStorefront`). Endpoint público `/api/store-settings/public`
  validado ao vivo (bloco `storefront` com defaults).
- **Frontend:** admin tela Identidade com seção "Vitrine" (faixa + parcelamento); storefront consome via
  `useStorefrontContent`/`useInstallmentConfig` (faixa, card e PDP). Storefront 236 / admin 167 testes verdes.

## FEATURE 2026-06-19 — Logs Estruturados (JSONL) com Correlação Cruzada — 1ª leva (ADR-049)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 809 unit + 304 integração (backend) + 162 admin + 220 storefront. Worker build ok. **Sem migration** (entidades já tinham `CorrelationId`).

- **Infra (Infrastructure/Observability/):** `CorrelationContext` (AsyncLocal, singleton) + `ICorrelationContext` (Application/Abstractions); `LogSanitizer` (MaskEmail/MaskDocument/SanitizeException); `SensitiveDataDestructuringPolicy` (redige props sensíveis de objetos `Store.*`); `LoggingFilesOptions` + `SerilogConfigurationExtensions.AddStructuredFileLogging` (sink File JSONL via `CompactJsonFormatter` + rotação/retenção/teto + Destructure policy + Enrich Application).
- **Application/Observability/:** `LogFields` (nomes canônicos), `LogEvents` (eventos estáveis), `LoggerEventExtensions.LogEvent` (campos como propriedades).
- **API:** `Program.cs` usa `AddStructuredFileLogging("logs/backend-.jsonl")`; `CorrelationIdMiddleware` refeito (valida/reutiliza/gera `X-Correlation-Id`, devolve header, publica em LogContext/Items/ICorrelationContext, +RequestId/TraceId); `GlobalExceptionHandler` inclui `correlationId` no ProblemDetails.
- **Worker:** `Program.cs` usa `AddStructuredFileLogging("logs/worker-.jsonl")`; novo `CorrelationJobFilter` (filtro global): correlationId por job + JobName/JobRunId + `job.started/completed/failed` com durationMs.
- **Instrumentação (1ª leva):** checkout (`CheckoutStarted/IdempotencyHit/Blocked/OrderCreated`), pagamento (`PaymentCreated/Approved/DuplicateBlocked`), webhook (`WebhookReceived/Duplicate/Processed/Ignored`), frete (`ShipmentCreated/CreationFailed`), estoque (`InventoryReserved/Insufficient`), jobs (`JobSkippedByFlag` nos 5 com flag + start/end/fail via filtro).
- **appsettings:** bloco `LoggingFiles` (Enabled/Path/RollingInterval/RetainedFileCountLimit=14/FileSizeLimitBytes=100MB/MinimumLevel) em API e Worker. `.gitignore` já cobre `logs/`.
- **Frontend:** `apiClient` (Store+Admin) **já** gerava/lia `X-Correlation-Id` e populava `ApiError.correlationId`; `ErrorState` ganhou prop `supportCode` ("Código de suporte: …") em ambos.
- **Deps:** `Serilog.Sinks.File` 5.0.0 + `Serilog.Formatting.Compact` 2.0.0 (compatíveis com Serilog 3.1.1; versões 6/3 exigiam Serilog 4).
- **Bugfix latente:** `Order.Create` usava dois `DateTime.UtcNow` (Created≠Updated) → timestamp único.
- **Testes:** +6 unit (`LogSanitizerTests`) +4 integração (`CorrelationIdTests`: header gerado/reutilizado/inválido + ProblemDetails com correlationId). Validado: JSONL real gerado com eventos `checkout.*`/`payment.*`/`shipment.*` + correlationId; 0 vazamento de token/senha/CVV.
- **2ª leva (planejada):** eventos de e-mail/LGPD/flags/issues-alerts + jobs secundários; carimbar correlationId em entidades criadas fora do HTTP. Docs: `observability.md` (novo), ADR-049, `security.md`, `operations.md`, `worker.md`, `architecture.md`, README.

## FEATURE 2026-06-18 — Validação de regras de negócio + flags efetivas + prontidão de venda (ADR-048)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 803 unit + 300 integração (backend) + 162 admin + 220 storefront. Worker build ok. Migration `AddOrderUpdatedAt` **gerada e aplicada** em dev.

- **Flags efetivas vs. planejadas (G1):** `FeatureFlagCatalog.NotYetEffective`/`IsImplemented`; DTO expõe `isImplemented`; `SetFeatureFlagCommand` rejeita alterar planejada (`feature_not_implemented`). Admin: badge "Planejada" + aviso "sem efeito nesta versão" + toggle desabilitado ("Em breve"). Planejadas: `Payments.RefundsEnabled`, `Shipping.ShipmentCreationEnabled`, `Emails.*`.
- **Loja respeita flags (G2):** `CreateOrderFromCartCommand.EnsureCheckoutAvailableAsync` (CheckoutEnabled + MaintenanceMode) e `AddItemToCartCommand` (CartEnabled + MaintenanceMode) → 409 `feature_disabled`. Storefront: `MaintenanceBanner` global, `CheckoutPage`/`CartPage`/`ProductDetailPage` bloqueiam com mensagem por motivo.
- **Jobs respeitam flags (G3):** `AbandonedCartRecoveryJob`, `DailyConsistencyCheckJob`, `DetectOperationalAlertsJob`, `FinancialReconciliationDailyJob`, `CleanupIdempotencyRecordsJob` checam a flag e pulam quando off.
- **Janela de cancelamento do cliente:** `Order.CanBeCanceledByCustomer`/`HasShipped`; `CancelOrderCommand` bloqueia cliente após `Shipped` (`order_already_shipped`); admin mantém regra própria (ADR-044). Storefront já alinhado por `CANCELABLE_ORDER_STATUSES`.
- **`Order.UpdatedAt`:** atualizado em cada transição/rastreio; migration `AddOrderUpdatedAt` (linhas existentes = `CreatedAt`).
- **Docs:** novos `business-rules.md`, `e2e-flows.md`, `testing/e2e-plan.md`; ADR-048 em `decisions.md` (+ linha na tabela); `feature-flags.md`, `README.md` atualizados.
- **Testes:** +18 unit (janela/UpdatedAt + catálogo efetiva×planejada) +3 integração (cancel pós-envio 409; checkout desligado 409; manutenção 409) +1 admin (flag "Planejada").
- **Comandos:** `dotnet ef migrations add AddOrderUpdatedAt -p src/Store.Infrastructure -s src/Store.Api` + `dotnet ef database update`.
- **Roadmap (não bloqueia V1):** webhook de pagamento real, exportação LGPD do titular, telefone anonimizado nullable, suíte E2E Playwright, teste de "job pulado por flag".

## FEATURE 2026-06-18 — Exportação de dados no Admin (CSV/XLSX) — full-stack (ADR-047)

**Branch:** `feat/operational-resilience`. **Verde:** 785 unit + 297 integração + 161 admin + 220 storefront (à época). **Sem migration** (usa `AdminAuditLog`). Dependência **ClosedXML**.

- **Application:** `AdminDataExportService` (EnsureEnabled + período obrigatório em pedidos + `Take(max+1)` → `export_limit_exceeded` + auditoria `DataExported`); `InternalsVisibleTo` p/ testes.
- **Infra:** `AdminExportQueries` (AsNoTracking + lookups em lote; LGPD: anonimizado mascarado, CPF só Administrator), `CsvExportWriter` (UTF-8+BOM/`;`/RFC-4180), `ClosedXmlExportWriter`.
- **API:** `Admin/AdminExportsController` (orders/customers/products, RBAC `Export*`, CPF só Administrator).
- **Admin FE:** `ExportMenu` (CSV/Excel) em Pedidos/Clientes/Produtos.
- **Docs:** ADR-047, `exports.md` (novo), `api.md`, `security.md`, `privacy.md`.

## FEATURE 2026-06-18 — Feature Flags e Kill Switch Operacional — full-stack (ADR-046)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 777 unit + 290 integração (backend) + 158 admin + 220 storefront. Migration `AddFeatureFlags` **gerada e aplicada** em dev.

- **Domínio (`Store.Domain/Configuration/`):** `FeatureFlag` (Change idempotente + motivo obrigatório p/ crítica; SyncCatalog preserva valor operacional) + `FeatureFlagCategory`. Novos: `OperationalAlertType.FeatureFlagDisabled`, `OperationalIssueType.AutomaticShipmentDisabled`, `AdminAuditAction.FeatureFlagChanged`, `AuditedEntityType.FeatureFlag`.
- **Application (`Store.Application/FeatureFlags/`):** `FeatureFlagKeys` + `FeatureFlagCatalog` (catálogo canônico/defaults/IsPublic); `IFeatureFlagService` (singleton, cache TTL 30s via snapshot, resolve repo scoped por `IServiceScopeFactory`, default seguro do catálogo); `IFeatureFlagSeeder` (idempotente); commands `SetFeatureFlagCommand` (audita + alerta crítico + invalida cache), queries List/GetByKey; `FeatureDisabledException`; `FeatureFlagOptions` (seção `FeatureFlags`).
- **3 kill switches integrados:** pagamento (`CreatePaymentCommand` exige `Payments.Enabled`+`FastCheckoutEnabled` → 409 `feature_disabled`); cotação de frete (`ResilientShippingService` respeita `Shipping.QuoteProviderEnabled`+`FallbackEstimatedQuoteEnabled`); envio automático (`PaymentApprovalService` pula criação + abre issue `AutomaticShipmentDisabled`; `ResilienceMaintenanceService.RetryShipmentCreationsAsync` não insiste).
- **Demais flags preparadas** (seedadas + UI + auditáveis, sem comportamento integrado): `Emails.*`, `Jobs.*`, `Store.*`. Webhook de pagamento fora da v1.
- **Infra:** `FeatureFlagConfiguration` (único em Key + índices), `FeatureFlagRepository`, DbSet, DI; seeder hosted service na API; bind options.
- **API:** `Admin/AdminFeatureFlagsController` (GET list/{key}, PUT {key}) RBAC `ViewFeatureFlags` (Admin+Auditor)/`ManageFeatureFlags` (Admin); `GlobalExceptionHandler` mapeia `FeatureDisabledException`→409 `feature_disabled`; `GET /api/store-settings/public` ganhou bloco `operational` (só flags públicas).
- **Comandos migration:** `dotnet ef migrations add AddFeatureFlags -p src/Store.Infrastructure -s src/Store.Api` + `dotnet ef database update`.
- **Testes:** +9 unit (domínio FeatureFlag + handlers Set) + 5 integração (lista, crítica sem motivo bloqueada, RBAC 403, bloco operacional público, desligar pagamento bloqueia POST /payments com restore).

## FEATURE 2026-06-18 — LGPD: privacidade, exclusão de conta e anonimização — full-stack (ADR-045)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 768 unit + 285 integração (backend) + 152 admin + 218 storefront. Migration `AddDataPrivacy` **gerada e aplicada** em dev.

- **Domínio (`Store.Domain/Privacy/`):** `DataPrivacyRequest` (agregado: Open/Approve/Reject/Complete/Cancel/Fail com guardas) + enums `DataPrivacyRequestType`/`Status`. `Customer` ganhou `IsAnonymized`/`AnonymizedAt`/`AnonymizationReason`/`DeletionRequestedAt`, campos de consentimento (Terms/Privacy/Marketing), `CanLogin` derivado (`!IsAnonymized && !IsDeleted`), e métodos `RecordSignupConsents`, `MarkDeletionRequested`/`ClearDeletionRequest`, `Anonymize` (idempotente: mascarra nome/e-mail/telefone/documento, anula senha/tokens, revoga marketing, limpa endereços owned).
- **Application (`Store.Application/Privacy/`):** `ICustomerAnonymizationService` (idempotente/transacional — também limpa carrinho/wishlist e encerra recuperação); comandos cliente `RequestAccountDeletion`/`CancelAccountDeletionRequest`/`UpdateMarketingConsent` + query `GetPrivacyOverview`; comandos admin `Approve`/`RejectDataPrivacyRequest` + queries `Search`/`GetById`; DTOs; `PrivacyOptions` (versões + frase). `RegisterCommand` exige `AcceptedTerms==true` + `AcceptsMarketing` (grava consentimentos). `LoginCommandHandler` bloqueia `!CanLogin`. `AbandonedCartQueryService` exclui anonimizado/deletado.
- **Infra:** `DataPrivacyRequestConfiguration` (índice único parcial de pendência), `DataPrivacyRequestRepository`, colunas no `CustomerConfiguration`, `WishlistRepository.RemoveAllForCustomerAsync` (ExecuteDelete), DbSet + DI; bind `PrivacyOptions` (seção `Privacy`).
- **API:** `AccountPrivacyController` (GET privacy, PUT marketing-consent, POST delete-request, POST delete-request/cancel) + `Admin/AdminDataPrivacyController` (list/get/approve/reject) com RBAC `ViewDataPrivacy`/`ManageDataPrivacy`. Novos `AdminAuditAction` (Approved/Rejected/CustomerAnonymized) + `AuditedEntityType.DataPrivacyRequest`. Permissões: Administrator (View+Manage), Auditor (View).
- **Comandos migration:** `dotnet ef migrations add AddDataPrivacy -p src/Store.Infrastructure -s src/Store.Api` + `dotnet ef database update`.
- **Testes:** +15 unit (domínio LGPD + handlers privacy) e +5 integração (overview/marketing, frase errada→409, aprovar→anonimiza+login bloqueado, rejeitar exige motivo, RBAC 403).
- **Fora da v1:** exportação de dados, CMP/cookie banner, denylist de JWT, hard delete de pedidos, 2FA. Textos `/privacy` e `/terms` são placeholder (revisar juridicamente).

## FEATURE 2026-06-17 — Proteção contra erro humano e validações fortes — full-stack (ADR-044)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 753 unit + 280 integração (backend) + 152 admin + 213 storefront. Migration `AddProductConcurrencyToken` **gerada e aplicada** em dev (sem alteração física de schema — `Up`/`Down` vazios; mapeia `xmin` de `Products`).

- **Estoque negativo / concorrência:** `Product` ganha concurrency token **`xmin`** (`UseXminAsConcurrencyToken` em `ProductConfiguration`) → `DbUpdateConcurrencyException` vira **409** `concurrency_conflict`. Domínio já bloqueava negativo (`DecreaseStock`/`EnsureCanBeSold`); mensagem de reserva agora traz "Disponível: X, solicitado: Y".
- **Ajuste manual (`UpdateStockCommand`):** novos campos `ExpectedCurrentStock?` (divergente → 409 `stock_conflict`) e `ConfirmLargeDecrease` (saída ≥50% do físico **ou** que zera → 409 `stock_large_decrease_confirmation`); idempotência opcional por header `Idempotency-Key` (scope `StockAdjust`); motivo/quantidade>0 já exigidos; grava `InventoryMovement` + `AdminAuditLog`.
- **Cancelamento (`CancelOrderCommand`):** `IsAdministrative` (definido pela controller) + `ConfirmationText`. Admin: **motivo obrigatório** + **digitar nº do pedido** (senão 409 `confirmation_required`); cliente segue sem exigências.
- **Estorno (`RefundOrderCommand`):** `ConfirmationText`; **motivo + nº do pedido obrigatórios**; mensagens dedicadas `already_refunded` / `refund_already_pending`.
- **Preço/Cupom:** `Product` bloqueia preço/promocional **zero**; `Coupon` percentual **1–100** (zero bloqueado); reforçado nos validators (`Create/UpdateProduct`, `CreateCoupon`).
- **Alertas críticos:** resolver/ignorar `OperationalAlert` `Critical` exige **nota** (409 `note_required`).
- **Mensagens:** `BusinessRuleException.Code` (opcional) propagado no campo `code` do ProblemDetails (`BusinessRuleCodes`); novo mapeamento de `DbUpdateConcurrencyException` no `GlobalExceptionHandler`.
- **Admin (UX):** novo `DangerousActionDialog` (impactos + motivo + digitar identificador) usado em cancelar/estornar; `StockAdjustmentForm` com prévia **atual → ajuste → final**, bloqueio de negativo e confirmação de saída grande; `Idempotency-Key` gerado por submit; nota obrigatória no alerta crítico.
- **Storefront:** sem mudança de código — já trata item indisponível/deletado no carrinho, cupom inválido/expirado e estoque; agora exibe as mensagens **mais claras** vindas do backend (`ApiError.detail`).
- **Testes:** +19 unit (estoque grande/expected/negativo/idempotência/movimento, cancel admin motivo/confirmação, refund motivo/confirmação, cupom %0, preço 0, alerta crítico nota) + 4 integração (estoque saída grande com/sem confirmação, expected mismatch, refund sem confirmação) + 2 admin (prévia/negativo no form) + reescrita dos modais de cancel/refund.
- **Comandos:** `dotnet ef migrations add AddProductConcurrencyToken -p src/Store.Infrastructure -s src/Store.Api` + `dotnet ef database update` (aplicada). `dotnet build`/`dotnet test` verdes; admin/storefront `lint`/`test`/`build` verdes.
- **Fora da v1 (arquitetura preparada):** maker-checker/2 pessoas, 2FA em ação crítica, permissão granular por ação, captcha, assinatura digital.

## FEATURE 2026-06-17 — Job diário de consistência — backend (ADR-043)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 734 unit + 276 integração + 150 admin + 213 storefront. **Sem migration** (sem mudança de schema).

- **Orquestrador:** `IConsistencyCheckService`/`ConsistencyCheckService` (Application/Operations) — **reusa** `IResilienceMaintenanceService`, `IInventoryReservationService`, `IShipmentService` (via maintenance), `IPaymentRefundService` (via maintenance), `IOperationalIssueService`, `IOperationalAlertService`; não reimplementa lógica.
- **Fase A (catch-all, idempotente, pulada em DryRun):** expira AwaitingPayment, expira reservas, retry frete (flag), retry estorno (flag), reconcilia pagamento (flag). Falha numa rotina → alerta `ConsistencyAutoFixFailure` + `Failed++`.
- **Fase B (detecções via `IConsistencyCheckQueries` read-only; muta só fora do DryRun):** R2 reserva órfã em pedido terminal → libera (AutoFixed); R10 pedido Canceled/Expired com pagamento Approved/LateApproved → issue PaymentApprovedAfterCancellation/OrderExpired (ManualReview, não reabre); R11 pagamento aprovado duplicado → issue + alerta crítico (FinancialReconciliationDivergence); R12 reserva consumida sem InventoryMovement → issue + alerta (**só detecta**, sem lançamento retroativo); R15 `RequiresManualReview` parado → alerta OrderStuck; R13/R14 issue aberta sem alerta ativo → garante alerta OperationalIssueOpen.
- **Classificação/resumo:** `ConsistencyAction` (NoOp/AutoFixed/IssueCreated/AlertCreated/RetryScheduled/ManualReviewRequired/Failed) + `ConsistencyCheckSummary` (logado com runId; **sem tabela**).
- **Idempotência:** status guards (`CanTransitionTo`), dedup de issue (`GetOpenByOrderAndType`), dedup de alerta (`DedupKey`), `InventoryMovement.DedupKey`, `xmin`; 2ª execução = no-op. **Batch** + **isolamento por item** (try/catch + `DiscardChanges`) + `MaxAutoFixPerRun`.
- **Worker:** `DailyConsistencyCheckJob` (`[DisableConcurrentExecution]`) registrado como `daily-consistency-check` (cron `ConsistencyCheck:Cron`, default `0 3 * * *`). Sempre registrado; só executa se `Enabled=true`.
- **Config:** seção `ConsistencyCheck` (Enabled, Cron, BatchSize, MaxAutoFixPerRun, DryRun, Retry*/Reconcile* flags, PaidWithoutShipmentMinutes, RequiresManualReviewHours). Bind em Infra DI.
- **Origem:** `OperationalAlert.Source="ConsistencyCheck"` + `metadataJson`/`correlationId=runId` nas issues. Único enum novo: `OperationalAlertType.ConsistencyAutoFixFailure`. Chaves novas em `OperationalAlertKeys`.
- **Testes:** +9 unit (R10/R11/R12/R15/R2/R13 + idempotência + isolamento de falha + scanned) + 3 integração (catch-all expira AwaitingPayment + idempotência; DryRun não muta; Enabled=false no-op).
- **Próximos passos:** execução manual/DryRun via Admin (Administrator + AdminAuditLog), tabela `ConsistencyCheckRun` para histórico, correção retroativa de estoque assistida — fora da v1.

## FEATURE 2026-06-17 — Reconciliação Financeira / Fechamento — full-stack (ADR-042)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 725 unit + 273 integração + 150 admin + 213 storefront. Migration `AddFinancialReconciliation` **gerada e aplicada** em dev.

- **Domínio (`Store.Domain/Finance/`):** `FinancialReconciliationRun` (agregado: período/provider, totais em `Money` owned, contadores, `Start`/`Complete`/`Fail`, coleção de itens) + `FinancialReconciliationItem` (divergência: valores comparados, `DivergenceType`/`Severity`/`Status`, `MarkReviewed`/`Ignore`/`Resolve`); enums `FinancialReconciliationStatus`/`ItemStatus`/`DivergenceType`/`DivergenceSeverity`/`Trigger`; records `FinancialReconciliationTotals`/`Counters`.
- **Motor (`Store.Application/Finance/`):** `FinancialReconciliationService` — casa interno×externo (por `ExternalPaymentId`, fallback `OrderNumber`), classifica divergências, calcula totais (Gross/Net/Fees/Refund/Chargeback; `GrossDifference = InternalGross − ProviderGross`; `NetDifference = InternalGross − Fees − ProviderNet`), persiste só divergências (`PersistMatchedItems=false`), emite alerta crítico + issue quando impacta pedido. Tolerância de centavos; pendência recente não é divergência.
- **Provider:** `IPaymentReconciliationProvider` + `ExternalPaymentReconciliationRecord` (Application); `FakePaymentReconciliationProvider` (Infra) deriva extrato dos pagamentos internos + taxa configurável + cenários (`Scenario`) injetáveis. Mercado Pago real fora da v1.
- **Persistência:** `IFinancialReconciliationRepository` + impl (runs/itens/`GetInternalPaymentsAsync`/`ExistsRunForPeriodAsync`); EF configs com `Money` owned (instância própria por navegação — bug conhecido), índices únicos parciais `(Run,Payment)` e `(Run,ExternalPaymentId)`. **Bug pego e corrigido:** projeção EF do owned `p.Amount.Amount` direto no construtor do record dentro do Join → refatorado para projeção anônima + map em memória; e `Start()` reusava a mesma instância `Money.Zero()` → trocado por instâncias distintas.
- **API:** `FinancialReconciliationController` (`api/admin/financial-reconciliation`): POST runs, GET runs/{id}/items, GET items/{id}, POST items/{id}/review|ignore|resolve. Commands/queries/DTOs + validators.
- **RBAC/Auditoria:** `Permission.View/ManageFinancialReconciliation` (Admin + Finance; Auditor não); `AdminAuditAction.FinancialReconciliationExecuted/ItemReviewed/Ignored/Resolved`; `AuditedEntityType.FinancialReconciliationRun/Item`. Tipos novos `OperationalAlertType.FinancialReconciliationDivergence` e `OperationalIssueType.FinancialReconciliationDivergence`.
- **Worker:** `FinancialReconciliationDailyJob` (fecha dia anterior, `[DisableConcurrentExecution]`, **desabilitado por config**, idempotente) registrado como `financial-reconciliation-daily`.
- **Config:** seção `FinancialReconciliation` em appsettings (DefaultProvider, AmountToleranceCents, PendingGraceMinutes, MissingInProviderCriticalMinutes, PersistMatchedItems, DailyJob, Fake).
- **Admin:** feature `financial-reconciliation` (types/services/hooks) + `FinancialReconciliationPage` (form de período + executar, seletor de execução, cards de totais, tabela de divergências com filtros) + `DivergenceDetailDialog` (ações por permissão); nav "Reconciliação", rota `/financial-reconciliation`, `permissions.ts` (Finance), MSW + 3 testes.
- **Testes:** +18 unit (domínio + motor: matched/taxa, amount/status/refund/chargeback/missing/duplicate, totais, provider inexistente) + 7 integração (run/list/RBAC Finance/Support/Auditor/customer + revisar divergência) + 3 admin.
- **Próximos passos:** Mercado Pago real, importação/exportação de extrato, contas a receber/DRE/fluxo de caixa, conciliação bancária, estorno parcial — arquitetura preparada.

## FEATURE 2026-06-16 — Central de Alertas Operacionais — full-stack (ADR-041)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 707 unit + 266 integração + 147 admin + 213 storefront. Migration `AddOperationalAlerts` **gerada e aplicada** em dev.

- **Domínio:** `OperationalAlert` (agregado) — `OperationalAlertType` (20: OrderStuck, PaymentFailed, PaymentReconciliationRequired, RefundFailed, ShipmentCreationFailed, ShipmentRetryExhausted, IntegrationFailure, IntegrationCircuitOpen, ExternalProviderTimeout, JobRepeatedFailure, WebhookProcessingFailure/OutOfOrder, LowStock/OutOfStock, EmailDeliveryFailure, StorageUploadFailure, AbandonedCartJobFailure, OperationalIssueOpen, ShippingFallbackOveruse, SecuritySuspiciousActivity), `OperationalAlertSeverity` (Info/Warning/Critical), `OperationalAlertStatus` (Open/Acknowledged/Resolved/Ignored). `Raise/RegisterOccurrence(escala só p/ cima)/Reopen/Acknowledge/Resolve/Ignore/AutoResolve`.
- **Dedup + reopen:** `IOperationalAlertService.RaiseAsync` — ativo → incrementa ocorrência; terminal recente (< `ReopenCooldownMinutes`=120) → reabre; senão cria. Índice **único parcial** `UX_OperationalAlerts_DedupKey_Active` (`Status IN (1,2)`). `OperationalAlertKeys` centraliza as dedup keys.
- **Detecção:** `OperationalAlertDetectionService` + `IOperationalAlertDetectionQueries` — pedidos travados por status, pago-sem-frete, reconciliação/estorno presos, fretes falhos, estoque baixo/zerado, e-mails falhando, **espelho 1:1 de `OrderOperationalIssue` aberta** (auto-resolve quando terminal). `SafeRaiseAsync` faz save por item + `IUnitOfWork.DiscardChanges()` no erro (lote tolerante a falha).
- **Tempo real:** `ResilienceExecutor` levanta `IntegrationCircuitOpen` (best-effort via `IServiceScopeFactory`); Worker `JobFailureAlertFilter` (Hangfire `IServerFilter`) levanta `JobRepeatedFailure`; job `detect-operational-alerts` (cron `*/15`, `[DisableConcurrentExecution]`).
- **RBAC/Auditoria:** `Permission.ViewOperationalAlerts` (Support/Finance/Logistics, **não** Auditor) + `ManageOperationalAlerts` (**só Administrator**). `AuditedEntityType.OperationalAlert`; `AdminAuditAction.OperationalAlert{Acknowledged,Resolved,Ignored}`.
- **API:** `OperationalAlertsController` (`api/admin/operational-alerts`) — Search (muitos filtros), summary, GetById, acknowledge/resolve/ignore.
- **Admin:** feature `operational-alerts` (types/services/hooks), `OperationalAlertsPage` + `OperationalAlertDetailDialog`, cartões de resumo, filtros, badges, ações por permissão; nav + rota; `permissions.ts` espelhado; **card simples no Dashboard** (`OperationalAlertsCard`); MSW handlers + testes.
- **Testes:** +9 unit (domínio `OperationalAlert` + dedup/reopen do serviço) + 5 integração (detecção→listagem→ações + RBAC) + 4 admin (página/detalhe/leitura-vs-gestão).
- **Próximos passos:** notificação push/e-mail de alerta, histórico de execução de jobs, Manage por domínio — fora de escopo da v1.

## FEATURE 2026-06-16 — Idempotência de checkout/pagamento e concorrência — full-stack (ADR-040)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 698 unit + 261 integração + 143 admin + 213 storefront. Migration `AddIdempotencyAndUniqueGuards` **gerada e aplicada** em dev.

- **Idempotência de requisição:** `IdempotencyRecord` (único `Scope,Key`) + `IIdempotencyService` (begin→complete; payload divergente=409; corrida arbitrada pelo índice único) + `IIdempotencyContext` (header `Idempotency-Key`, lido por `HttpIdempotencyContext`). Scopes: Checkout/PaymentCreate/Refund/ShipmentCreate. TTL 48h + job `cleanup-idempotency-records`.
- **Checkout:** `CreateOrderFromCart` reivindica a key (header ?? `checkout:{cartId}:{cart.UpdatedAt.Ticks}`) ANTES da checagem de carrinho vazio; replay devolve o pedido existente; FailAsync libera a key em falha. `Order.CartId` (rastreável, não-único).
- **Pagamento:** dedup de "pagamento ativo por pedido" (retorna existente) + índice único parcial `UX_Payments_OrderId_Active` (Status∉{Refused,Canceled}) + header opcional + `xmin` concurrency token.
- **Estoque:** `ConsumeReservations` pula se já há reserva `Consumed` (pedido,produto); `InventoryMovement.DedupKey` único parcial (consume/refund/cancel) — sem baixa/movimento dobrado.
- **E-mail:** `EmailLog.DedupeKey` agora **único parcial**. **Webhook:** já idempotente (`ProcessedExternalEvent`).
- **Concorrência:** `GlobalExceptionHandler` traduz `DbUpdateException`(23505)→409; `[DisableConcurrentExecution]` nos jobs (retry frete/estorno, reconciliação, limpeza).
- **Migration `AddIdempotencyAndUniqueGuards`:** `IdempotencyRecords`, `Orders.CartId`, `InventoryMovements.DedupKey`(único parcial), `EmailLogs.DedupeKey`→único parcial, `UX_Payments_OrderId_Active`, `xmin` em Payment (coluna de sistema; AddColumn gerado removido à mão).
- **Front:** Store gera/reusa `Idempotency-Key` por tentativa de checkout (header em createOrder/createPayment). Admin já protege ações críticas (isLoading/disabled) + backend idempotente.
- **Testes:** +4 integração (checkout same-key/409/concorrência, pagamento dedup) + 5 unit (IdempotencyRecord).
- **Docs:** ADR-040, `worker.md` (novo), `api.md`, `database.md`, `payment.md`, este arquivo, checklist.
- **Próximos passos:** outbox/saga/distributed-lock(Redis)/event-sourcing como evolução — arquitetura preparada.

## FEATURE 2026-06-16 — Resiliência de integrações externas (timeout/retry/fallback/idempotência) — full-stack (ADR-039)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 693 unit + 257 integração + 143 admin + 213 storefront. Migration `AddExternalResilience` **gerada e aplicada** em dev. Pacote `Microsoft.Extensions.Http.Resilience` (Polly v8); bump `Microsoft.Extensions.Http` 8.0.0→8.0.1.

- **Camada padronizada:** `IResilienceExecutor` + pipelines nomeadas (`shipping-quote`/`shipment-creation`/`payment`/`refund`/`email`/`storage`/`zipcode`) da seção `ExternalIntegrations`: Timeout(total) → Retry(exponencial+jitter, só transitórios) → CircuitBreaker(opcional). Logs estruturados sem segredo. Predicado transitório×permanente + `TransientIntegrationException`.
- **Frete checkout:** `ResilientShippingService` — timeout 3s + fallback estimado (config) marcando `ShippingSnapshot.Source=Estimated`+`Message`; `ShippingQuoteDto`/`OrderShippingDto` ganham `isEstimated`/`message`/`serviceName`.
- **Criação de envio:** pipeline `shipment-creation` (timeout/backoff/CB) + idempotency key; **sem fallback** — issue + Worker retry (mantido ADR-035).
- **Pagamento:** cobrança via vault sob pipeline `payment`, **retry só com idempotency key**; timeout/incerteza → `RequiresReconciliation` + issue `PaymentReconciliationRequired` + job `reconcile-pending-payments` (consulta `GetPaymentStatusAsync`, nunca recobra). **Sem fallback financeiro.**
- **Estorno:** pipeline `refund` + idempotency; timeout mantém `RefundPending` (não `RefundFailed`).
- **E-mail:** Resend sob pipeline `email` (timeout/retry); **dedup** por `EmailLog.DedupeKey` (wired nos e-mails de pedido). **CEP:** pipeline `zipcode` + fallback manual. **Storage:** `ResilientFileStorageProvider` (timeout/retry, buffer p/ reenvio; não salva URL em falha).
- **Migration `AddExternalResilience`:** `Payments.RequiresReconciliation/ReconciliationReason/ReconciliationRequestedAt`(+idx), `Orders.ShippingSnapshot_Source/_Message`, `EmailLogs.DedupeKey`(+idx).
- **Front:** Store mostra "frete estimado"+mensagem (checkout/resumo); Admin mostra selo "estimado" no pedido + label de issue `PaymentReconciliationRequired`.
- **Testes:** +13 unit (executor Polly, fallback frete, reconciliação, refund pendente, dedup e-mail) + 2 storefront (CartSummary estimado).
- **Docs:** ADR-039, `shipping.md`, `payment.md`, este arquivo, checklist.
- **Próximos passos:** OpenTelemetry/métricas, roteamento multi-provider, DLQ/outbox, alertas — arquitetura preparada.

## FEATURE 2026-06-16 — Delete lógico (soft delete) de Produto/Categoria/Cliente/Cupom — full-stack (ADR-038)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 680 unit + 257 integração + 143 admin + 211 storefront. Migration `AddSoftDelete` **gerada e aplicada** em dev.

- **Decisão central:** não excluir fisicamente Produto/Categoria/Cliente/Cupom — `ISoftDeletable`
  (`IsDeleted`/`DeletedAt`/`DeletedByAdminUserId`/`DeleteReason`), distinto de `IsActive`. **Restore incluído.**
- **Domínio:** `SoftDelete`/`Restore` nas 4 entidades; guardas endurecidas (`Product.EnsureCanBeSold`,
  `Coupon.CanBeUsed/EnsureCanBeUsed`, `Activate()` bloqueia removido). Categoria não removível com produtos ativos.
- **Sem Global Query Filter:** filtros explícitos (`SoftDeleteScope`); Store sempre exclui removidos.
- **Unicidade parcial:** índices únicos `WHERE IsDeleted=false` (Sku/Slug/Email/Code) → reuso após remoção;
  restore bloqueia (409) se identificador já estiver em uso por ativo.
- **Bloqueios:** login, criação de carrinho e checkout barram cliente removido; checkout barra produto/cupom removido.
- **RBAC:** `DeleteProducts/Categories/Customers/Coupons` — só Administrator. Auditoria em delete/restore
  (novas ações `*SoftDeleted`/`*Restored`; `AuditedEntityType.Customer`).
- **API:** `DELETE` + `POST .../restore` (4 recursos); `GET /api/products|categories/admin?status=`; `status` em
  `GET /api/customers|coupons`.
- **Frontend:** Admin com filtro de status (Removidos), badge "Removido", ações Remover/Restaurar (gated por permissão)
  + modal explicando delete lógico, nas 4 telas. Store: detalhe removido 404, carrinho marca item indisponível e
  bloqueia checkout; cupom removido erra ao aplicar.
- **LGPD:** delete lógico de cliente ≠ anonimização (documentado em security.md; anonimização = futuro).
- **Docs:** ADR-038, database.md, api.md, security.md, checklist, este arquivo.
- **Próximos passos:** anonimização LGPD/esquecimento; lixeira dedicada; bulk delete; restore com merge avançado.

## FEATURE 2026-06-10 — Snapshots e Versionamento Histórico no Pedido — full-stack (ADR-037)

**Branch:** `feat/operational-resilience` (não commitado). **Verde:** 665 unit + 244 integração + 142 admin + 211 storefront. Migration `AddOrderHistoricalSnapshots` aplicada em dev (com backfill).

- **Pedido = documento histórico:** congela snapshots da compra; exibição usa sempre o snapshot.
- **Domínio:** `OrderItem` ganha SKU/imagem/categoria/`OriginalUnitPrice`/`PriceSource`/`LineTotal` (promo derivado);
  VOs `CustomerSnapshot`, `CouponSnapshot`, `ShippingSnapshot`, `OrderAddressSnapshot` (com destinatário);
  enum `PriceSource`; `Customer.Document/Type` (PF/PJ, opcional, LGPD); `Payment` ganha Provider/Installments/CardBrand/CardLast4.
- **Checkout:** `CreateOrderFromCart` resolve nome de categoria + ETA do frete e passa os snapshots a `Order.Create`.
  `IShippingService` agora retorna `ShippingCalculation` (custo + ETA).
- **DTOs/E-mails:** `OrderDto` expõe customer/coupon/shipping/recipient + item rico; e-mails usam snapshot do cliente.
- **Migration + backfill:** preços derivados do UnitPrice; produto/cliente/cupom do estado atual com fallback.
- **Frontend:** admin e storefront exibem SKU/imagem/preço pago (original riscado em promo)/cupom/frete/destinatário.
- **Bug EF resolvido:** owned `Money` não pode compartilhar instância entre navegações (UnitPrice/OriginalUnitPrice,
  ShippingCost/ShippingSnapshot.Cost, Discount/CouponSnapshot) → `Order.Create` clona via helper `Copy`.
- **Docs:** ADR-037, database.md, api.md, este arquivo, checklist.
- **Próximos passos:** variantes/peso/dimensões e módulo fiscal completo como evolução; coletar Document no cadastro/checkout.

## FEATURE 2026-06-09 — Resiliência Operacional e Estados Inválidos — full-stack (ADR-034/035/036)

**Branch:** `feat/operational-resilience`. **Build/testes verdes:** 657 unit + 244 integração + 142 frontend (admin).

- **Decisão central:** pagamento aprovado tardiamente **NÃO reabre pedido** — vira `LateApproved`,
  abre `OrderOperationalIssue`, tenta estorno automático e, falhando, vai para revisão manual.
- **Domínio:** novos status de pedido (`Expired/Failed/RequiresManualReview`) e pagamento
  (`RefundPending/RefundFailed/LateApproved/RequiresManualReview`); máquina de estados endurecida
  (`CanTransitionTo`); agregados novos `OrderOperationalIssue`, `Shipment` (+`ShipmentStatus`),
  `ProcessedExternalEvent`; enums de issue (type/status/severity).
- **Application:** `IPaymentApprovalService` unifica checkout-cartão/simulate/webhook (corrige
  oversell do cartão — KI-005); `IPaymentRefundService` (estorno resiliente Begin/Confirm/Fail);
  `IShipmentService` (criação resiliente — falha não cancela pedido); `IOperationalIssueService`
  (dedup); `IIdempotencyGuard`; `IResilienceMaintenanceService` (jobs); comandos/queries de issue
  (resolve/ignore/retry) + RBAC (`View/ManageOperationalIssues`).
- **Infra:** EF configs + repos; `FakeShippingProvider` e `FakePaymentGateway.RefundAsync`
  configuráveis (modos de falha); migration **`AddOperationalResilience` aplicada em dev**.
- **API:** `OperationalIssuesController` (`/api/admin/operational-issues`); `PaymentWebhookController`
  (`/api/payments/webhook`, atrás de `Resilience:PaymentWebhookEnabled`).
- **Worker:** jobs `expire-awaiting-payment-orders`, `retry-shipment-creation`, `retry-failed-refunds`,
  `detect-stuck-orders`.
- **Frontend admin:** feature `operational-issues` (lista/filtros/detalhe/resolver/ignorar/retry,
  estados loading/empty/error, gating por permissão) + nav + rota.
- **Bugs corrigidos:** KI-005 (cartão não consumia reserva → oversell) e KI-004 (`DbSet.Update` em
  entidade recém-`Add`ada → `DbUpdateConcurrencyException`, pego nos testes de integração).
- **Docs:** ADR-034/035/036, `docs/operations.md`, KNOWN-ISSUES, este arquivo, checklist.
- **Próximos passos sugeridos:** ligar webhook com provider real (validar HMAC); evoluir e-mails
  transacionais de revisão; reabertura manual como feature futura.

## FEATURE 2026-06-09 — Hardening de Segurança (Store/Admin) — full-stack (ADR-033)

- **Rate limiting** (limiter nativo ASP.NET, sem dependência nova): políticas por IP em
  login cliente/admin, reset/reenvio de código e recuperação de carrinho + limite global
  anônimo. Rejeição **429 ProblemDetails + Retry-After**. Seção `RateLimiting` (desligável;
  **off por padrão nos testes de integração**).
- **Lockout brute-force só admin**: `AdminUser.FailedLoginAttempts/FirstFailedLoginAt/LockoutUntil`
  (5 falhas/15 min → bloqueio 15 min). Resposta segue **401 genérico**. Cliente fica só no rate
  limit (evita DoS de bloqueio). Seção `AdminLockout`.
- **Anti-timing**: `IPasswordHasher.VerifyDummy` (PBKDF2 de custo equivalente) quando o e-mail
  não existe — nos logins de cliente e admin.
- **`AdminAccessLog`** (agregado/tabela append-only, separado do `AdminAuditLog`): `LoginSucceeded/
  Failed/BlockedInactive/LockedOut/AccessDenied/Unauthenticated`. Login instrumentado no handler;
  401/403 em `/api/admin/*` via `IAuthorizationMiddlewareResultHandler`. E-mail **mascarado**.
  `IAdminAccessLogger` (commit próprio, resiliente) + `IAdminAccessContext`. Endpoint
  `GET /api/admin/access-logs` (`ViewAuditLog`).
- **Security headers** (`SecurityHeadersMiddleware`): nosniff, X-Frame-Options, Referrer-Policy,
  Permissions-Policy, **CSP conservadora** (isenta no Swagger); **HSTS** condicional (prod);
  **limite global de corpo 1 MB** (uploads 20 MB com allowlist já existente).
- **CSRF**: avaliado — só Bearer em header, sem cookies → não se aplica (documentado, nada de
  anti-forgery artificial). **XSS**: front sem `dangerouslySetInnerHTML` (verificado); documentado.
  **CORS**: mantido sem wildcard, por ambiente.
- **Frontend**: login cliente e admin tratam **429** com mensagem genérica + `Retry-After`.
- **Migrations APLICADAS no banco local** (nova regra): regularizada a pendente
  `AddAbandonedCartRecovery` + nova **`AddAdminAccessLogAndLockout`** (`dotnet ef database update`).
- **Testes**: unit **624** (lockout domínio + AdminLogin handler: unknown/inactive/wrong/locked/
  success + acesso logado), integração **244** (headers presentes; erro sem stack; access log de
  login falho com e-mail mascarado; 401/403 logados; access-logs exige ViewAuditLog; rate limit 429).
  Storefront +1 (429). Backend `build`/`test` verde; Worker build ok.
- **Docs**: ADR-033, `security.md`, `authentication.md`, `api.md`, `database.md`.

## FEATURE 2026-06-08 — Recuperação de Carrinho Abandonado — full-stack (ADR-032)

- **Domínio:** `AbandonedCartRecovery` (agregado próprio) + enum `AbandonedCartRecoveryStatus`
  (Pending→Sent→Clicked→Recovered; Expired/Skipped/Failed). Token opaco (32 bytes base64url)
  com **hash SHA-256** persistido (plaintext nunca vai ao banco). `Cart` ganhou
  `CreatedAt`/`UpdatedAt` + `Touch()` (chamado nos handlers de carrinho). `Customer` ganhou
  `AcceptsMarketingEmails` (opt-in default `true`, LGPD).
- **Application:** `IAbandonedCartRecoveryService` (orquestra a passada; idempotente,
  resiliente a falha individual) + `IAbandonedCartQueryService` (read-model SQL de
  elegibilidade) + `IAbandonedCartRecoveryRepository`. `RecoverCartCommand` (valida token,
  marca clique, devolve `CartDto`). `CartEmailHtml` (tabela de itens, escapada). Checkout
  (`CreateOrderFromCartCommand`) marca `Recovered` na transação. Options `Jobs:AbandonedCart`.
- **Infra:** EF config + repo + read-model; migration **`AddAbandonedCartRecovery`** (gerada,
  **NÃO aplicada**): `Carts.CreatedAt/UpdatedAt`+índice, `Customers.AcceptsMarketingEmails`
  default true, tabela `AbandonedCartRecoveries` com únicos em `CartId`/`TokenHash`. Template
  white-label `customer.cart.abandoned` (seed idempotente) + preview gerado.
- **API/Worker:** `GET /api/store/cart/recover?token=` (público; 404 inválido / 410 expirado).
  Job recorrente `abandoned-cart-recovery` (`*/30 * * * *`) no `Store.Worker`.
- **Storefront:** rota `/cart/recover` + `RecoverCartPage` (restaura carrinho local, redireciona
  para `/cart`, estados de loading/erro amigáveis). Service `recoverCart`.
- **Testes:** unit **615** (domínio do recovery + Cart.Touch + serviço + RecoverCart handler),
  integração **237** (elegibilidade read-model: itens/janela/opt-out/duplicidade; endpoint
  válido/inválido/expirado; conversão no checkout). Storefront **4** novos (válido/expirado/
  inválido/sem token). Backend `dotnet build`/`test` ok; Worker build ok.
- **Docs:** ADR-032, **`docs/abandoned-cart.md`** (novo), `EMAILS.md`, `database.md`, `api.md`,
  `Store.Worker/README.md`.
- **Config:** padrão opt-in `true` para `AcceptsMarketingEmails` (documentado); tela admin de
  configuração = evolução futura (v1 via appsettings).
- **Pendência operacional:** aplicar `dotnet ef database update` (inclui `AddAbandonedCartRecovery`).

## FEATURE 2026-06-08 — Trilha de Auditoria Administrativa — backend (ADR-031)

- **Domínio:** `AdminAuditLog` (imutável, `Entity`) + enums `AdminAuditAction` (28) e
  `AuditedEntityType` (9). Snapshots do ator (nome/email/role) e do recurso; campos
  JSON before/after/metadata. Sem mutadores. Migration `AddAdminAuditLogs` (gerada;
  **não aplicada** em banco). Tabela `AdminAuditLogs` com `jsonb` + 5 índices.
- **RBAC:** nova role `Auditor` (`AdminRole`) com **só** `Permission.ViewAuditLog`.
  **Segregação:** `Administrator` agora = todas EXCETO `ViewAuditLog`. `RolePermissions`/
  `AdminRoleInfo` atualizados; teste do invariante ajustado.
- **Registro explícito:** `IAdminAuditLogger` (no-op p/ não-admin; só encena, handler
  comita → transacional) + `IAdminAuditContext` (impl `AdminAuditContext` na API, lê
  claims + IP/UA/correlation). Sanitizador redige pass/hash/token/cvv/pan/… (defesa em
  profundidade). JWT admin ganhou claim `name`.
- **Handlers instrumentados:** produtos (criar/editar/preço/ativar/desativar/estoque),
  categorias (4), pedidos (cancelar/status/rastreio), pagamentos (refund/aprovar/recusar),
  cupons (criar/ativar/desativar), usuários admin (criar/editar/role/ativar/desativar/reset),
  identidade/settings. Cancel/refund: log ANTES da chamada ao `IOrderCancellationService`.
- **Endpoints:** `AuditLogsController` `GET /api/admin/audit-logs[/{id}]` (`ViewAuditLog`),
  filtros (usuário/ação/entidade/período/busca) + paginação backend. Sem escrita.
- **Testes:** unit **590** (logger/sanitizer/no-op + instrumentação + RolePermissions),
  integração **229** (Auditor acessa; Administrator/Support/Finance/Logística 403; cliente/anon;
  ação real gera log; filtros; sem dados sensíveis; sem endpoints de escrita). Worker build ok.
- **Docs:** ADR-031, `security.md`, `api.md`, `architecture.md`, `database.md`, `authentication.md`.
- **Pendência operacional:** aplicar `dotnet ef database update` (migrations AddAdminUsers + AddAdminAuditLogs).

## FEATURE 2026-06-07 — RBAC / Permissionamento do Admin — backend (ADR-030)

- **Identidades separadas:** novo aggregate `AdminUser` (tabela `AdminUsers`),
  distinto de `Customer`. Enum `AdminRole` (Administrator/Support/Finance/Logistics),
  **1 role por usuário**. Migration `AddAdminUsers` (gerada; **não** aplicada em banco
  ainda). Seed migrou de `Customers` → `AdminUsers` (Administrator ativo; senha do
  operador definitiva). `Customer.Role`/`PromoteToAdmin` ficaram ociosos.
- **Autorização por permissão:** enum `Permission` + mapa `RolePermissions`
  (Application, fonte única; Administrator = todas). Mecanismo `[RequirePermission]` +
  `PermissionPolicyProvider` + `PermissionAuthorizationHandler` (Api). **Todos** os
  controllers `AdminOnly` convertidos para permissões granulares. `CustomerOrAdmin`
  preservado; bypass de ownership em pagamentos/clientes agora exige `View*`.
- **Login admin separado:** `AdminAuthController` (`/api/admin/auth/login|me|change-password`).
  JWT carrega `Admin` + role específica + claim `mcp`. `AdminUsersController`
  (CRUD + activate/deactivate + reset-password, `ManageAdminUsers`) e `RolesController`.
  Senha **temporária gerada** (exibida 1×) + troca obrigatória no 1º acesso
  (`MustChangePasswordActionFilter`).
- **Regras:** não ficar sem Administrator ativo (409 em deactivate/demote); inativo
  não loga (401 genérico); nunca retorna hash; admin não criável pela loja.
- **Testes:** unit **573**, integration **218** (verde). Worker build ok.
- **Docs:** ADR-030, `docs/security.md` (novo), `authentication.md` e `api.md`
  atualizados (endpoints + matriz).
- **Próximo:** aplicar `dotnet ef database update` ao subir o stack.

## FEATURE 2026-06-07 — Histórico de movimentação de estoque (livro-razão) — backend

- **Domínio:** `InventoryMovement` (imutável) + enum `MovementType` (13 tipos).
  Snapshots de produto + saldos Physical/Reserved/Available before/after. Migração
  `AddInventoryMovements` (índices ProductId/CreatedAt/MovementType/OrderId/...).
- **`IInventoryMovementService`** = ponto único de criação. Registra em:
  CreateProduct (InitialStock), UpdateStock (**ManualAdjustment, Reason obrigatório**),
  e em todo o ciclo de reserva (created/consumed/released/expired) + cancelamento/
  reembolso (Cancellation/Refund). `IOrderCancellationService` agora recebe `isRefund`.
- **Queries/Endpoints:** `GET /api/inventory-movements` (global, filtros) e
  `GET /api/products/{id}/inventory-movements` (por produto), AdminOnly. Imutável
  (sem update/delete).
- **Testes:** unit 526, integration 187 (verde). `docs/INVENTORY-MOVEMENTS.md`, ADR-029.

## FEATURE 2026-06-06 — Dashboard executivo — backend

- **Endpoint único** `GET /api/dashboard?from&to` (AdminOnly) → `DashboardDto`.
- **`IDashboardRepository`** (EF GROUP BY/SUM/COUNT/COUNT DISTINCT, SelectMany em
  itens) agrega: totais (receita/pedidos/clientes pagantes), receita por dia/mês,
  pedidos por status, top produtos/categorias/clientes, pagamentos, estoque, cupons.
- **`GetDashboardQuery`** resolve período + comparativo vs. período anterior +
  granularidade (dia/mês). Inventário usa catálogo (id/stock) + reservas ativas.
- **Testes**: unit 516 (handler: KPIs/comparativo/sem dados/granularidade),
  integration 178 (endpoint: 401/403/empty/deltas; agregações pesadas rodam no PG).
  `docs/DASHBOARD.md`, ADR-028.

## FEATURE 2026-06-06 — Reserva de estoque concorrente — backend

- **Domínio:** agregado `InventoryReservation` (Active/Consumed/Released/Expired,
  ExpiresAt). Migração `AddInventoryReservations`.
- **Disponível = físico − reservas ativas** (nunca persistido). Físico **deixa de
  cair na criação do pedido**: cria reserva `Active` com lock pessimista
  (`SELECT ... FOR UPDATE`) em transação (`IUnitOfWork.ExecuteInTransactionAsync`).
- **Consumo no pagamento aprovado** (`DecreaseStock`); **liberação** na recusa;
  **restock automático** no cancelamento/reembolso antes do envio (flag legado).
- **Hangfire** `InventoryReservationCleanupJob` (1/min) expira reservas vencidas.
- **DTOs de produto** com `stock`/`reservedStock`/`availableStock` (lote, sem N+1).
- **Concorrência:** "último item" → só um pedido reserva; outro recebe erro amigável;
  nunca negativo (teste de 2 pedidos paralelos).
- **Testes:** unit 513, integration 174 (verde). `docs/INVENTORY.md`, ADR-027.

## FEATURE 2026-06-06 — Módulo de Notas Fiscais (NF-e) — backend

- **Domínio:** agregado `OrderInvoice` (PDF/XML em R2, 1 nota/pedido via índice
  único parcial, exclusão lógica). Migração `AddOrderInvoices`. `OrderStatus`
  ganhou `AwaitingInvoice` (9) e `InvoiceIssued` (10) entre Preparing e Shipped,
  com transições novas (admin controla; Preparing→Shipped direto ainda vale).
- **Application:** CRUD (`Create/Update/Delete`) com upload via `IFileStorageProvider`,
  queries `Search/GetById/GetByOrderId`, `ChangeOrderStatus` cobre os 2 status novos.
  Eventos `OrderInvoicePending/Issued/Cancelled` → timeline (recorder, cancel via
  reason marker `invoice_cancelled`) + 3 templates de e-mail
  (`customer.order.invoice_pending|issued|cancelled`).
- **API:** `GET/POST/PUT/DELETE /api/invoices` (AdminOnly, multipart) +
  `GET /api/orders/{id}/invoice` (dono-ou-admin).
- **Testes:** unit 506, integration 169 (verde). ADR-026; `docs/api.md`.

## FEATURE 2026-06-06 — Carrinho + wishlist anônimos + merge no login — backend

- **Merge endpoints (UNIÃO, nunca perde):**
  - `POST /api/wishlist/merge` (`MergeWishlistCommand`) — une ids locais com o
    backend, ignora duplicados/produtos inexistentes, retorna ids finais.
  - `POST /api/carts/sync` (`SyncCartCommand`) — une itens; qtd final = **máximo**
    entre local e backend (respeita estoque); cria carrinho se necessário.
  - `PUT /api/carts/items` (`ReplaceCartItemsCommand`) — substitui todo o carrinho
    (write-through logado; propaga remoções).
- Endpoints baseados no `CurrentUser` (não no cartId). `CartItemInput(ProductId, Quantity)`.
- **Testes**: unit 491, integration 161 (verde). ADR-025 em `docs/decisions.md`.

## FEATURE 2026-06-06 — Wishlist (favoritos) — backend

- **Domínio**: agregado `CustomerWishlistItem` (`CustomerId`, `ProductId`, `CreatedAt`),
  índice **único** `(CustomerId, ProductId)` + índice `(CustomerId, CreatedAt)`
  (migração `AddCustomerWishlist`). `CreatedAt` injetado via `IDateTimeProvider`.
- **Application**: `AddWishlistItem` (idempotente), `RemoveWishlistItem`,
  `ToggleWishlistItem` (`{ isFavorite }`), `ListWishlist` (paginado, mais recentes
  primeiro), `ListWishlistIds`, `ExistsWishlistItem`. `IWishlistRepository` com
  join wishlist→produto e `GetFavoritedProductIdsAsync` (lote, **sem N+1**).
- **Produtos**: `ProductSummaryDto`/`ProductDto` ganharam `IsFavorite` (default `false`),
  preenchido em `List/Search/GetById` quando há cliente autenticado
  (`ProductFavoriteMapper`).
- **API**: `GET /api/wishlist`, `GET /api/wishlist/ids`, `POST /api/wishlist/{productId}`
  (toggle), `DELETE /api/wishlist/{productId}` — `CustomerOrAdmin`.
- **Testes**: unit 485, integration 157 (verde). Build solução OK.
  Docs: `api.md`, `decisions.md` (ADR-024).

## FEATURE 2026-06-04 — Assets visuais da loja (logo + banner da home)

- `StoreSettings` ganhou `LogoStorageKey`, `HomeHeroImageUrl`, `HomeHeroStorageKey`
  (migração `AddStoreAssetFields`). Logo/banner agora são geridos por **upload**
  (saíram do `UpdateStoreSettingsCommand`); `SetLogo/ClearLogo/SetHomeHero/ClearHomeHero`.
- Comandos `UploadStoreAssetCommand`/`RemoveStoreAssetCommand` (reusam
  `IFileStorageProvider` + `IImageProcessor`; key fixa `store-assets/*.webp` + URL
  `?v=ticks` p/ cache busting). Endpoints `POST/DELETE /api/store-settings/{logo|home-hero}`
  (AdminOnly) + `GET /api/store-settings/public` (anônimo) p/ o storefront.
- E-mails já consomem `LogoUrl` (layout white-label) — refletem a logo enviada.
- Testes: unit 475, integration 149 (verde). Build API/Worker OK. Docs: `STORAGE.md`, `api.md`.

## HOTFIX 2026-06-03 — Telefone celular + e-mail de confirmação

- **Telefone de cliente = celular BR obrigatório** `(00) 00000-0000` (11 dígitos):
  `Customer.SetPhone` (`PhoneRegex = ^[1-9][0-9]9[0-9]{8}$`, persiste só dígitos)
  + validators `Register`/`CreateCustomer`/`UpdateCustomer`. Fixo (10 dígitos) e
  DDI (`+55`) rejeitados. **Admin seed** corrigido de `00000000000` →
  `11999999999` (o placeholder antigo quebrava o startup na nova regra).
- **E-mail de confirmação** (`customer.account.email_confirmation`): botão
  "Confirmar meu e-mail" com URL `{{websiteUrl}}/verify-email?email={customerEmail}`
  e **fallback relativo** quando não há WebsiteUrl (helper `ButtonHrefAlways`).
- **Testes**: unit 471, integration 142 (verde). Build da API e do Worker OK.
- Causa-raiz e regressões em `docs/KNOWN-ISSUES.md` (KI-002) e `docs/EMAILS.md`.

---

## Estado atual

```text
Status geral:        FEATURE STORAGE R2 + IMAGENS DE PRODUTO — CONCLUÍDA (2026-06-03).
Fase atual:          —
Última atualização:  2026-06-03 (Cloudflare R2 atrás de IFileStorageProvider; ProductImage + WebP/thumb; admin/storefront com imagens reais).
Último comando:      dotnet test / npm test / npm run build.
Build Store.sln:     SUCESSO — 0 erros (ImageSharp 3.1.11, sem advisory).
Testes unitários:    467 / 467 aprovados.
Testes integrados:   141 / 141 aprovados.
Storefront:          lint OK · 164 / 164 · build OK (imagens reais em card/detalhe/carrinho + fallback).
Admin Panel:         lint OK · 79 / 79 · build OK (seção "Imagens do produto": upload/listar/principal/remover).
Migração:            AddProductImages (tabela ProductImages).
Repositório git:     inicializado (branch main).
```

## FEATURE — Cloudflare R2 + imagens de produto (2026-06-03)

> Storage profissional atrás de abstração desacoplada (ADR-023). Backend 467 unit + 141 integração; admin 79; storefront 164. Tudo verde.

- **Abstração.** `IFileStorageService` → **`IFileStorageProvider`** (key-based, retorna `StorageKey/PublicUrl/ContentType/SizeBytes`; delete por key; `GetPublicUrl`). Novo `IImageProcessor` + `StorageKeys`.
- **Providers** (`Store.Infrastructure/Services/Storage/`): `LocalFileStorageProvider`, `S3CompatibleFileStorageProvider` (base AWS SDK S3), `CloudflareR2StorageProvider`, `AzureBlobFileStorageProvider` (refatorado). `ImageSharpImageProcessor` (WebP máx 1600px + thumb 400px).
- **Domínio.** `ProductImage` (entidade) agregada por `Product`: `AddImage` (1ª = principal), `SetMainImage`, `RemoveImage` (promove nova principal). EF `ProductImageConfiguration` + migração `AddProductImages`; repo faz `Include(p => p.Images)`.
- **Application.** `AddProductImageCommand` (otimiza+upload original/thumb+persiste), `SetMainProductImageCommand`, `RemoveProductImageCommand` (apaga do storage), `ListProductImagesQuery`. `ProductDto.Images` + `ProductSummaryDto.MainImageUrl`.
- **API.** `POST/GET/PATCH {id}/main/DELETE` em `/api/products/{id}/images`. Limite `Storage:MaxUploadSizeMb` (5). Dev: `Program.cs` serve `LocalBasePath` em `/uploads`.
- **Config.** appsettings (R2 vazio), Development=Local, Production=CloudflareR2; `.env.example` com `Storage__R2__*`. **Sem secrets no código.**
- **Frontend.** Admin: `ProductImageUpload` reescrito (drag/drop, preview, lista, principal, remover c/ confirmação, toasts). Storefront: `ProductImage` (fallback) em card/grid/detalhe (galeria) + carrinho.
- **Testes.** Unit: domínio imagens, `StorageKeys`, validators (tipo/tamanho/vazio), handlers (upload/main/remove). Integração: `ProductImagesEndpointsTests` (upload/list/main/delete com provider Local). Admin: `ProductImageUpload.test`. Storefront: `ProductCard.test`.
- **Docs.** Novo `docs/STORAGE.md`; ADR-023; README, api.md, cloud-azure.md atualizados.
- **Fix latente.** `AddApplication` escaneia o Mapster `GlobalSettings` uma única vez (evitava "Adapt already called" quando vários hosts de teste re-escaneavam).

## HOTFIX — Confirmação (botão/banner), endereços e regra 30d (2026-06-03)

> Blocos A-G. Backend 454 unit + 137 integração; storefront 162; admin 75. Tudo verde.

- **A.** Template de confirmação com botão **"Confirmar meu e-mail"** → `/verify-email?email=` + texto explícito; `customerEmail` adicionado ao modelo (register/resend).
- **B.** Banner: **"Confirmar e-mail"** dispara código + toast + redirect para `/verify-email`; **"Reenviar"** respeita cooldown. `VerifyEmailPage` aceita `?email=` e funciona sem sessão (link do e-mail).
- **C.** Regra dos 30 dias **validada ao vivo** com `gustavoliracriado30@gmail.com`: login → `purchaseBlocked=true`; checkout → **403 `purchase_blocked`**. Documentado em `docs/authentication.md`.
- **D.** Endereços editar/excluir: domínio `UpdateAddress` + `RemoveAddress` (promove principal); `PUT`/`DELETE /api/customers/{id}/addresses/{addressId}`; storefront (editar/excluir + modal, removido texto "não suportado"); admin (editar via diálogo + excluir com confirmação).
- **E.** Testes: domínio `CustomerAddressTests`, integração (PUT/DELETE/promove/permissões), storefront (AddressesPage editar/excluir/modal, banner, verify), etc.
- **F/G.** Docs (authentication, api) + validação final.

## HOTFIX — Confirmação de e-mail, checkout e e-mails (2026-06-02) — EM ANDAMENTO

> Prioridade sobre features. Trabalhado por fases.

**Fase 1 — Menu admin (CONCLUÍDA):** nav lateral e atalhos do Dashboard agora com
**Categorias antes de Produtos**.

**Fase 2 — Política de confirmação no backend (CONCLUÍDA):**
- `Customer`: novos campos `CreatedAt` + `EmailConfirmationSentAt`; método `IsPurchaseBlocked(now)` (não confirmado há > 30 dias) e cooldown de reenvio (`CanResendConfirmationCode`, 2 min). Migração `AddCustomerCreatedAtAndConfirmationSentAt` (default `now()` p/ backfill).
- **Login deixou de bloquear** quem não confirmou (era o bug central). O estado vai no `AuthenticatedUserDto`/sessão: `EmailConfirmed` + `PurchaseBlocked`.
- **Checkout** (`CreateOrderFromCartCommand`) lança `PurchaseBlockedException` (403, code `purchase_blocked`) quando não confirmado há > 30 dias.
- **Reenvio** com cooldown → `EmailConfirmationCooldownException` (429, `retryAfterSeconds`).
- Testes: `CustomerConfirmationPolicyTests` (bloqueio 30d, cooldown), `AuthHandlerTests` (login não bloqueia; >30d marca PurchaseBlocked), integração de auth atualizada (login pré-confirmação → 200; reenvio imediato → 429).

**Pendentes:** Fase 3 (máscara telefone — função já correta, falta auditar aplicação nos forms), Fase 4 (storefront: /verify-email standalone, banner global, bloqueio no checkout), Fase 5 (e-mails de pedido ricos: itens/endereço/pagamento), Fase 6 (docs + validação final dos dois fronts).

---

## SPRINT TEMPLATES HTML WHITE-LABEL (2026-06-02)

**Status: CONCLUÍDA.** Detalhe arquitetural em `docs/decisions.md` (ADR-022) e guia em `docs/EMAILS.md`.

### Objetivo
Transformar os e-mails de texto puro/HTML pobre em templates HTML profissionais,
responsivos e **white-label** (sem marca fixa), sem recriar a infra da ADR-021.

### O que foi feito
- **Layout mestre** `EmailLayout` (Infra): tabelas + CSS inline, 600px, header
  (logo opcional/nome) + card + rodapé; Gmail/Outlook/Apple Mail/mobile; sem
  imagens externas.
- **`HtmlEmailComposer`** (`IHtmlEmailComposer`): escaping anti-XSS por padrão,
  raw para chaves `*Html`, slots `{{...}}` (whitelist) e condicionais
  `{{#if}}`/`{{#unless}}`. Compõe conteúdo + layout + marca.
- **`StoreBrandingOptions`** (seção `Branding`, Options Pattern): white-label com
  fallbacks neutros; cores validadas (hex) e URLs `http(s)`.
- **Seed reescrito** com fragmentos ricos (título, card, CTA, barra de status,
  código). **Upgrade idempotente e seguro**: só troca templates cujo HtmlBody
  ainda é o default legado (preserva edições do operador).
- **Relatórios admin**: estoque baixo → **tabela** (destaque por nível); resumo
  comercial → **dashboard** de cards + tabela de produtos + **empty state**.
- **`SendEmailJob`** integra o composer; texto-plano ganha cabeçalho/rodapé.
- **Config**: `Branding` em appsettings (API + Worker) e `.env.example`; refs de
  marca fixa ("Lotus") removidas (white-label).
- **Testes**: `HtmlEmailComposerTests` (XSS/escaping, raw, condicionais, slots,
  fallback/branding custom, todos os templates limpos), `EmailPreviewGenerator`.

### Validação
- `dotnet build Store.sln`: 0 erros / 0 avisos.
- `dotnet test` (unit): 430/430.
- Previews HTML gerados em `docs/email-previews/`.

---

## PRÓXIMO PASSO — Identidade da loja editável pelo admin (2026-06-02)

**Status: CONCLUÍDA.** Evolui a marca de "só Options" para persistida e editável
em runtime. Detalhe em `docs/decisions.md` (ADR-022, nota de atualização).

### O que foi feito
- **Domain:** entidade singleton `StoreSettings` (valida cor hex / URL http(s)).
- **Persistência:** EF config + DbSet + repo + migração `AddStoreSettings`.
- **Application (CQRS):** `GetStoreSettingsQuery`, `UpdateStoreSettingsCommand` (+validator), DTO, `IStoreBrandingProvider`.
- **Branding por banco:** `StoreBrandingProvider` resolve marca efetiva (DB > env > defaults). `HtmlEmailComposer` recebe a marca por parâmetro; `SendEmailJob` resolve no envio.
- **API:** `GET/PUT /api/store-settings` (AdminOnly).
- **Admin-panel:** feature `settings` (services/hooks/schemas/types), `StoreSettingsForm`, página *Identidade da loja*, rota `/settings`, item de nav, teste.
- **Testes:** unit `StoreSettingsTests` + `StoreBrandingProviderTests` (442 total); integração `StoreSettingsEndpointsTests`; front `StoreSettingsForm.test` (73 admin).

### Validação
- Backend: `dotnet build` 0/0; unit 442/442; integração verde.
- Admin-panel: lint OK, 73/73, build OK.

---

## PRÓXIMO PASSO — Envio de e-mail de teste dinâmico (2026-06-02)

**Status: CONCLUÍDA.** Disparo de teste com template real + cliente real.

### O que foi feito
- **Application:** `ListEmailTemplatesQuery` (templates ativos), `SendTestEmailCommand` (+validator) que monta modelo de exemplo abrangente (nome/e-mail reais + placeholders de exemplo, incl. `itemsHtml`/`bodyHtml` via `CommercialSummaryHtml`) e enfileira via `IEmailDispatcher`; DTOs `EmailTemplateSummaryDto`/`SendTestEmailResultDto`.
- **API:** `EmailTemplatesController` — `GET /api/email-templates`, `POST /api/email-templates/test-send` (AdminOnly). Template/cliente inexistente ⇒ 404.
- **Admin-panel:** feature `emails` (services/hooks/types), `TestEmailModal` (dropdown de template + busca/seleção de cliente + disparar), botão "Enviar e-mail de teste" na tela *Identidade da loja*.
- **Testes:** integração `EmailTemplatesEndpointsTests` (lista, test-send enfileira EmailLog, 404s, 401/403); front `TestEmailModal.test` (envia template ao cliente; botão desabilitado sem cliente).

### Validação
- Backend: build 0/0; unit 442/442; integração verde (EmailTemplatesEndpointsTests 5/5).
- Admin-panel: lint OK, 75/75, build OK.

---

## SPRINT E-MAIL — Resend + EmailLog + envio assíncrono via Hangfire (2026-05-29)

**Status: CONCLUÍDA.** Detalhe arquitetural em `docs/decisions.md` (ADR-021) e guia em `docs/EMAILS.md`.

### Objetivo
Envio real de e-mail via Resend, mantendo Fake em Dev, com histórico (`EmailLogs`),
templates e processamento **assíncrono** via Worker/Hangfire. Chave **nunca** versionada.

### Entregas
- **Abstrações (Application):** `IEmailDispatcher`, `IEmailProvider` (+`EmailMessage`/`EmailSendResult`), `IEmailLogRepository`, `IEmailTemplateRenderer`.
- **Domain:** `EmailLog` (Pending→Sent/Failed, `ProviderMessageId`, `RetryCount`, `CorrelationId`, `PayloadJson`) + `EmailStatus`.
- **Infrastructure:** `EmailOptions`/`EmailResendOptions` (+`EmailOptionsValidator` com `ValidateOnStart`), `FakeEmailProvider`, `ResendEmailProvider` (HttpClientFactory), `HangfireEmailDispatcher`, `SendEmailJob` (`[Queue("emails")]`, retry transitório/permanente), `EmailLogRepository` + `EmailLogConfiguration`.
- **Migration:** `20260529142042_AddEmailLogs` (tabela `EmailLogs` + índices Status/CreatedAt/CorrelationId).
- **Call-sites migrados** para `IEmailDispatcher`: `RegisterCommand`, `ResendConfirmationCodeCommand`, `ForgotPasswordCommand`, `OrderEmailHandlers` (created/paid/preparing/shipped/delivered + admin) e os reports `LowStockReportService` / `CommercialSummaryService`.
- **Novo handler:** `OrderCanceledEmailHandler` (cliente + admin). Novos templates seed: `customer.order.cancelled`, `admin.order.cancelled`, `admin.order.refunded`.
- **Hangfire:** API ganhou o **cliente** (enfileira, sem servidor); Worker processa filas `emails`+`default`.
- **Bug latente corrigido:** `OrderRepository.GetByIdAsync` agora usa `FindAsync` — o e-mail `customer.order.created` nunca era construído porque o pedido recém-criado não estava no banco durante o dispatch.
- **Removidos:** `IEmailSender`, `FakeEmailSender`, `SmtpEmailSender` e pacote **MailKit** (some o warning de vuln moderate).

### Testes
- Unit novos: `FakeEmailProviderTests`, `ResendEmailProviderTests` (payload + não loga ApiKey + 4xx/5xx), `HangfireEmailDispatcherTests`, `SendEmailJobTests`, `EmailOptionsValidatorTests`. Render/auth tests ajustados.
- Integração nova: `EmailLogsIntegrationTests` (register/forgot/order-created geram EmailLog Pending; `SendEmailJob` com Fake marca Sent).
- **Resultado:** 400 unit + 124 integração verdes. Worker compila.

### Segurança
`Email__Resend__ApiKey` lida só de env/user-secrets; nunca em código, appsettings versionado, README ou logs. `.env.example` traz placeholder. `Provider=Resend` sem ApiKey **falha no boot**.

### Validação frontend
Sem mudança de UI nesta sprint. Conferência verde: admin-panel (lint OK, 70/70, build OK) e storefront (lint OK, 152/152, build OK).

---

## BUGFIX SPRINT 4 — Refund vai para Cancelled + modais de confirmação (2026-05-31)

QA reportou que admin → "Reembolsar pagamento" levava o pedido a `Refunded`, gerando inconsistência semântica: Refunded é status financeiro (do Payment), não comercial (do Order). Sprint reorganizou a regra e adicionou modais de confirmação para todas as operações destrutivas.

### Onde a regra de refund foi corrigida
**`OrderCancellationService` é a fonte única**. Os três fluxos convergem para ele:
- Cliente cancela → `CancelOrderCommand` → `IOrderCancellationService.CancelWithAutoRefundAsync(restockItems: false)`.
- Admin cancela (PATCH `/cancel`) → mesma rota.
- Admin reembolsa (POST `/refund`) → `RefundOrderCommand` → faz pré-checks (status do pedido + Approved no payment) → `IOrderCancellationService.CancelWithAutoRefundAsync(restockItems: <admin choice>)`.

O serviço internamente:
1. Restock opcional dos itens (`IncreaseStock` antes da transição — falha aborta tudo).
2. `order.Cancel(reason)` (transição para `Canceled`).
3. Se houver payment Approved → `payment.Refund(clock.UtcNow)`.
4. Tudo na mesma `UnitOfWork.SaveChangesAsync()`.

### Mudanças de domínio para garantir o invariante
- `Order.AllowedTransitions` removeu Paid→Refunded e Delivered→Refunded.
- `Delivered` virou estado terminal (não vai a lugar nenhum).
- `Order.Refund()` foi **removido** do agregado.
- `OrderRefundedDomainEvent` foi **removido**.
- `OrderRefundedEmailHandler` foi **removido** (comentário explicativo no arquivo). Side-effect: o e-mail antigo "customer.order.refunded" / "admin.refund.completed" não dispara mais. Para reativar como "cancelado com reembolso", abrir sprint dedicada para adicionar handler de `OrderCanceledDomainEvent` + template.
- `OrderStatusHistoryRecorder` deixou de implementar `IDomainEventHandler<OrderRefundedDomainEvent>`.
- `ChangeOrderStatusCommandHandler` agora rejeita explicitamente `NewStatus = Refunded` com mensagem amigável (orientando o admin a usar "Reembolsar pagamento").
- `CommercialSummaryService` substituiu a linha "Reembolsados" por "Cancelados" no resumo diário.
- `OrderStatus.Refunded` continua no enum **apenas** por compatibilidade com rows antigas no `OrderStatusHistory` (dados históricos).

### Confirmação explícita

**`Order.Status = Refunded` não existe mais em nenhum fluxo do sistema.**

Garantido por:
1. `Order.cs`: `Order.Refund()` foi deletado — não há método de domínio que produza essa transição.
2. `Order.AllowedTransitions` não tem mais nenhuma entrada cujo destino seja `Refunded`.
3. `ChangeOrderStatusCommand`: caso `Refunded` removido do switch; o handler lança `ValidationException` se chegar essa intenção.
4. `RefundOrderCommandHandler` delega ao `OrderCancellationService`, que chama `order.Cancel(reason)` (Canceled).
5. Frontend admin: select de "Alterar status" não oferece mais "Refunded" como próximo estado (transições atualizadas no `allowedNextStatuses`).
6. Teste explícito `RefundOrder_OrderNeverEndsInRefundedStatus` valida a invariante via handler.

### Onde os modais foram implementados
- **Cliente — `storefront/src/pages/account/OrderDetailPage.tsx`**:
  - Modal já existia. Texto e botões atualizados: descrição cita o refund automático ("Caso exista pagamento aprovado, ele será reembolsado automaticamente"); botões `Voltar` / `Cancelar pedido`.
- **Admin (cancelar pedido) — `admin-panel/src/pages/orders/OrderDetailPage.tsx`**:
  - Mesmo modal pré-existente. Texto atualizado para a mesma frase do cliente; botões `Não` / `Sim, cancelar`.
- **Admin (reembolsar pagamento) — `admin-panel/src/pages/payments/PaymentDetailPage.tsx`**:
  - Modal pré-existente (chamava "Reembolsar pedido"). Renomeado para "Reembolsar pagamento", descrição agora menciona "O pedido será automaticamente cancelado", botões `Não` / `Sim, reembolsar`. Restock + Motivo opcional mantidos como campos operacionais úteis (não era parte do bug).

Todos reutilizam o componente `Dialog` (Radix) do Design System interno — nenhum modal novo foi criado.

### Testes criados / ajustados
**Backend (unit)**
- `OrderHandlerTests`:
  - `RefundOrder_PaidWithRestock_IncreasesStockAndRefunds`: assertion ajustada (`Order.Status` agora `Canceled`, `Payment.Status` `Refunded`).
  - `RefundOrder_PaidWithoutRestock_DoesNotChangeStock`: idem; payment também verificado.
  - `RefundOrder_CalledTwice_DoesNotDoubleRefund` (novo): confirma idempotência — segunda chamada falha com `BusinessRuleException` no pré-check; `Payments.Update` recebido exatamente 1 vez.
  - `RefundOrder_OrderNeverEndsInRefundedStatus` (novo): confirma a invariante de status comercial.
- `OrderCancellationServiceTests`: assinatura atualizada para `restockItems: false` nas chamadas diretas ao serviço (mantém os 7 cenários do sprint 3).

**Backend (integration)**
- `OrdersEndpointsTests.PostRefund_PaidOrder_Restock_Returns204_AndIncreasesStock`: agora exige `OrderStatus.Canceled` no GET pós-refund.

**Frontend (admin)**
- `OrderDetailPage.test.tsx`: 3 novos testes para o modal de cancelamento (abre + texto da regra + botões; "Não" fecha sem PATCH; "Sim, cancelar" dispara PATCH).
- `PaymentDetailPage.test.tsx` (novo arquivo): 3 testes para o modal de refund (abre + texto + botões; "Não" não chama POST /refund; "Sim, reembolsar" chama).

**Frontend (storefront)**
- `OrderDetailPage.test.tsx`: 3 novos testes do modal de cancel (abre + texto sobre refund; "Voltar" fecha sem PATCH; "Cancelar pedido" dentro do modal dispara o PATCH).

### Resultado dos builds
- **Backend**: `dotnet build` → SUCESSO, 0 erros, 2 avisos (NU1902 MailKit, preexistente).
- **Storefront**: `npm run build` → OK.
- **Admin**: `npm run build` → OK.

### Resultado dos testes
- **Backend**: 382 unit + 120 integration = **502 verdes**.
- **Storefront**: 152 / 152 verdes.
- **Admin**: 70 / 70 verdes.

### Arquivos alterados
**Backend (prod)**
- `src/Store.Domain/Orders/Order.cs` (AllowedTransitions + remoção do `Refund()`)
- `src/Store.Domain/Orders/OrderRefundedDomainEvent.cs` (deletado)
- `src/Store.Application/Orders/Services/IOrderCancellationService.cs` (assinatura ganhou `restockItems`)
- `src/Store.Application/Orders/Services/OrderCancellationService.cs` (passa a fazer restock; injeta `IProductRepository`)
- `src/Store.Application/Orders/Commands/CancelOrderCommand.cs` (passa `restockItems: false`)
- `src/Store.Application/Orders/Commands/ChangeOrderStatusCommand.cs` (rejeita `Refunded`, repassa `restockItems: false` no Canceled)
- `src/Store.Application/Orders/Commands/RefundOrderCommand.cs` (refator: delega ao serviço, mantém pré-checks)
- `src/Store.Application/Orders/EventHandlers/OrderEmailHandlers.cs` (remove `OrderRefundedEmailHandler`)
- `src/Store.Application/Orders/EventHandlers/OrderStatusHistoryRecorder.cs` (remove handler do `OrderRefundedDomainEvent`)
- `src/Store.Application/Reports/CommercialSummaryService.cs` ("Reembolsados" → "Cancelados")

**Backend (tests)**
- `tests/Store.UnitTests/Application/Orders/OrderHandlerTests.cs` (3 ajustes + 2 novos)
- `tests/Store.UnitTests/Application/Orders/OrderCancellationServiceTests.cs` (assinatura)
- `tests/Store.IntegrationTests/Api/OrdersEndpointsTests.cs` (1 assertion)

**Frontend storefront**
- `frontend/storefront/src/pages/account/OrderDetailPage.tsx` (texto + botão do modal)
- `frontend/storefront/src/pages/account/OrderDetailPage.test.tsx` (+3 testes)

**Frontend admin**
- `frontend/admin-panel/src/pages/orders/OrderDetailPage.tsx` (texto + botões do modal de cancel; `allowedNextStatuses` sem Refunded)
- `frontend/admin-panel/src/pages/payments/PaymentDetailPage.tsx` (texto + botões do modal de refund)
- `frontend/admin-panel/src/pages/orders/OrderDetailPage.test.tsx` (+3 testes do modal de cancel)
- `frontend/admin-panel/src/pages/payments/PaymentDetailPage.test.tsx` (novo arquivo, +3 testes)
- `frontend/admin-panel/src/tests/msw/handlers.ts` (+handlers `GET /api/payments/:id`, `simulate-approval`, `simulate-refusal`)

### Possíveis impactos futuros
- Quem tinha dados históricos com `Order.Status = Refunded` continua vendo o badge "Reembolsado" na UI (label segue no enum por compatibilidade). Novos refunds nunca produzirão esse estado.
- O e-mail de refund (`customer.order.refunded` + `admin.refund.completed`) **não dispara mais**. Para reativar como "Cancelado com reembolso automático", abrir sprint dedicada (adicionar handler de `OrderCanceledDomainEvent` + template).
- A linha "Reembolsados" do resumo comercial diário virou "Cancelados". Quem dependia do número específico de refunds para reporting precisará agrupar diferentemente.
- O `ChangeOrderStatusCommand` agora lança `ValidationException` se receber `NewStatus = Refunded`. Quem chamava esse fluxo (improvável — UI nunca mais oferece) recebe 400. Documentado na mensagem de erro.

---

## BUGFIX SPRINT 3 — Cancelamento aciona reembolso automático (2026-05-30)

QA identificou estado inconsistente: pedido Cancelado + pagamento Pago. A regra a partir desta sprint: cancelar um pedido reembolsa automaticamente o pagamento associado quando ele estiver Approved — operação atômica, idempotente, mesma fonte para cliente e admin.

### Onde a regra foi implementada
- **`src/Store.Application/Orders/Services/OrderCancellationService.cs`** — fonte única da regra.
  - Carrega o pedido → `order.Cancel(reason)`.
  - Carrega `payments.GetByOrderIdAsync`; se status == `Approved`, chama `payment.Refund(clock.UtcNow)` e `_payments.Update(payment)`.
  - Tudo na mesma `UnitOfWork.SaveChangesAsync()` — transação atômica.
  - Logs: `"Order {OrderId} cancelled. Payment {PaymentId} automatically refunded."` quando refund ocorre; mensagem informativa quando não há refund a aplicar.
- **`CancelOrderCommandHandler`** (cliente + admin via `PATCH /api/orders/{id}/cancel`) — delega ao serviço.
- **`ChangeOrderStatusCommandHandler`** (admin via `PATCH /api/orders/{id}/status` com `NewStatus=Canceled`) — delega ao mesmo serviço, evita duplicação.

### Como a idempotência foi garantida
1. **Filtro de status do pagamento** — o serviço só chama `Refund()` quando `payment.Status == Approved`. Pagamentos `Pending`, `Refused`, `Canceled` e `Refunded` ficam intocados.
2. **Domínio bloqueia transições inválidas** — `Payment.AllowedTransitions[Refunded] = []` e `Order.AllowedTransitions[Canceled] = []`. Mesmo que alguém chame `Refund()` ou `Cancel()` duas vezes, o domínio lança `Invalid*StatusTransitionException` antes de qualquer dano.
3. **Mesma transação UnitOfWork** — refund e cancel só são persistidos juntos. Se uma das operações falhar, nada é salvo.
4. **Cobertura por teste explícito** — `CancelTwice_OnlyOneRefundIsApplied` valida que a segunda chamada lança e que o `_payments.Update` foi recebido exatamente 1 vez.

### Mudança no domínio
- `Order.AllowedTransitions[Paid]` agora inclui `Canceled` (além de `Preparing` e `Refunded`). Antes da sprint, um pedido Pago só podia ir para Preparing ou Refunded — bloqueava o cenário "cliente cancela pedido pago". O comentário no domínio explica que a Application/Service cuida do refund junto.

### Testes criados
- **Unit (Application)** — `tests/Store.UnitTests/Application/Orders/OrderCancellationServiceTests.cs` (7 cenários):
  1. Cliente cancela pedido pago → refund automático.
  2. Cliente cancela pedido com pagamento Pending → mantém Pending.
  3. Cliente cancela pedido cujo pagamento já está Refunded → não tenta refund de novo.
  4. Admin cancela via `ChangeOrderStatusCommand` pedido pago → refund automático.
  5. Admin cancela via `ChangeOrderStatusCommand` pedido com pagamento Pending → mantém.
  6. Idempotência: segunda chamada lança InvalidOrderStatusTransitionException, e o `_payments.Update` continua sendo apenas 1.
  7. Pedido sem pagamento associado → cancela normalmente, nenhum refund.
- **Integration** — `tests/Store.IntegrationTests/Api/OrdersEndpointsTests.cs` (+3 testes):
  - `PatchCancel_PaidOrder_RefundsPaymentAutomatically` (fluxo completo: cria pedido → cria payment → simula approval → cancel → verifica refund via GET).
  - `PatchCancel_OrderWithPendingPayment_DoesNotRefund`.
  - `AdminChangeStatus_ToCanceled_PaidOrder_RefundsAutomatically`.

### Resultados
- **Backend build**: SUCESSO — 0 erros, 2 avisos (NU1902 MailKit, preexistente).
- **Backend tests**: 380 unit + 120 integration = **500 verdes**.
- **Storefront**: 149 / 149 testes, lint OK, build OK.
- **Admin**: 64 / 64 testes, lint OK, build OK.

### Arquivos alterados
- **Backend (prod)**
  - `src/Store.Application/Orders/Services/IOrderCancellationService.cs` (novo)
  - `src/Store.Application/Orders/Services/OrderCancellationService.cs` (novo)
  - `src/Store.Application/Orders/Commands/CancelOrderCommand.cs` (refactor: delega ao serviço)
  - `src/Store.Application/Orders/Commands/ChangeOrderStatusCommand.cs` (case `Canceled` delega ao serviço; case removido do switch)
  - `src/Store.Application/DependencyInjection.cs` (registra `IOrderCancellationService`)
  - `src/Store.Domain/Orders/Order.cs` (`AllowedTransitions[Paid]` ganhou `Canceled`)
- **Backend (tests)**
  - `tests/Store.UnitTests/Application/_Infra/ApplicationTestHost.cs` (+ helper `Resolve<T>()`)
  - `tests/Store.UnitTests/Application/Orders/OrderCancellationServiceTests.cs` (novo, 7 testes)
  - `tests/Store.IntegrationTests/Api/OrdersEndpointsTests.cs` (+3 testes de fluxo completo)
- **Frontend storefront**
  - `frontend/storefront/src/features/orders/hooks.ts` (`useCancelOrder` agora invalida `payments.all`)
- **Frontend admin**
  - `frontend/admin-panel/src/features/orders/hooks.ts` (`useCancelOrder` e `useChangeOrderStatus` invalidam `payments.all`)

### Possíveis impactos futuros
- A transição `Paid → Canceled` agora é válida pelo domínio. Se algum outro fluxo (ex.: import de pedidos legados, scripts admin) tentar essa transição direta sem passar pelo `OrderCancellationService`, o pedido vai para Canceled mas o pagamento permanece Approved — o estado inválido que a sprint baniu volta a ser possível. Mitigação: rodar todos os cancelamentos via `CancelOrderCommand` ou `ChangeOrderStatusCommand` (a UI já faz).
- O storefront `OrderDetailPage` do cliente não exibe status de pagamento atualmente — o usuário não vê a inconsistência via UI hoje, mas a tela admin de detalhe sim. Após esta sprint, o admin verá o pagamento Refunded automaticamente (`useSearchPayments` é invalidado via `useCancelOrder`/`useChangeOrderStatus`).
- E-mails: o `OrderCanceledDomainEvent` continua disparando, mas não há handler de e-mail dedicado para esse evento (apenas `OrderStatusHistoryRecorder` registra). O `Payment.Refund()` não dispara evento de domínio, então o `OrderRefundedDomainEvent` (que tem e-mail handler) NÃO é disparado. Se a stakeholder pedir e-mail customizado "Cancelado com reembolso", abrir nova sprint para adicionar template + handler.
- A regra força a fonte única (`OrderCancellationService`). Se uma futura feature precisar cancelar SEM refund (caso de chargeback, por exemplo), criar comando separado e não reaproveitar esse caminho.

---

## BUGFIX SPRINT 2 — SKU, Cupons, Reset Password (2026-05-29)

QA manual continuou apontando ajustes. Sprint focada em 4 frentes: dropdown rico de SKU no cadastro, SKU editável no edit, coluna "Tipo" na listagem de cupons e fluxo completo de recuperação de senha.

### Bug 1 — SKU agora é dropdown/autocomplete no cadastro
- **Backend** — novo `GET /api/products/skus?search=&page=&pageSize=` (AdminOnly) com payload rico `{ productId, sku, productName, isActive }`. Repositório ganha `SearchBySkuAsync` (LIKE em SKU e nome, paginação em memória — escala fine até dezenas de milhares de produtos).
- **Frontend (admin)** — componente reutilizável `SkuCombobox` com debounce 250 ms, ARIA combobox, estados loading/vazio/erro. Mostra SKU + nome do produto + badge "Inativo" quando aplicável. Substitui o `SkuAutocompleteInput` antigo (deletado, junto com seu teste).
- **Testes** — 3 unit + 1 integration (`GetSkus_Admin_ReturnsPagedPayloadWithProductMetadata` + 401 anon) + 5 testes RTL do `SkuCombobox` (loading, vazio, erro, selecionar fecha, edit-mode oculta o próprio SKU).

### Bug 2 — SKU editável no Edit Product
- **Backend** — `Product.ChangeSku(Sku)` no domínio (sem dependência da Application). `UpdateProductCommand` agora aceita `Sku`; handler valida unicidade contra outros produtos via `ExistsBySkuAsync` (mesmo SKU do próprio produto é permitido). `UpdateProductRequest` na controller também recebeu o campo.
- **Frontend (admin)** — `ProductForm` deixa de bloquear o input no modo edit; passa a usar o `SkuCombobox` com `selfSku` (filtra a si mesmo das sugestões). Schema `updateProductSchema` ganha `skuSchema`.
- **Testes** — 2 integration novos (`PutProduct_ChangeSku_PersistsNewSku`, `PutProduct_SkuOfAnotherProduct_Returns400`) + atualização do teste de `ProductForm` para o novo comportamento (SKU editável + role=combobox).

### Bug 3 — Coluna "Tipo" + valor formatado por tipo na listagem de cupons
- **Frontend (admin)** — bug raiz: tipo era `0 | 1` numérico, mas o backend serializa enum como string ("Percentage"/"FixedAmount") via `JsonStringEnumConverter`. Resultado: `c.type === 1` sempre falso, todos viravam "R$". Migrado `CouponType` para string union. Nova coluna `Tipo` com Badge (Percentual/Valor Fixo); valor agora é `10%` ou `R$ 25,00` via `formatBRL`. `CouponFormPage` passa a enviar `"Percentage"`/`"FixedAmount"` no POST.
- **Testes** — 1 RTL novo cobrindo header da coluna, label de tipo (Percentual/Valor Fixo) e formato do valor por tipo. MSW fixtures atualizados para o wire format string.

### Bug 4 — Fluxo de recuperação de senha (completo)
- **Backend**
  - `Customer` ganha `PasswordResetCode` + `PasswordResetCodeExpiresAt`, métodos `RequestPasswordReset` (gera código 6 dígitos, TTL 30 min default) e `ResetPassword` (consome o token, troca o hash, invalida o token).
  - `ForgotPasswordCommand` e `ResetPasswordCommand` na Application. ForgotPassword é **silencioso/neutro** (não vaza account enumeration).
  - 2 endpoints em `AuthController`: `POST /api/auth/forgot-password` (200 neutro), `POST /api/auth/reset-password` (204).
  - Email template seed `customer.account.password_reset` (HTML + texto).
  - Migration `AddCustomerPasswordReset` (aplicada no DB).
- **Frontend (storefront e admin)**
  - Rotas lazy `/forgot-password` e `/reset-password` em ambos os apps (admin paridade UX).
  - `LoginForm` ganha link "Esqueci minha senha".
  - Páginas com validação Zod (email/code/password forte/confirmPassword igualdade). Sucesso redireciona para `/login` com toast.
  - Serviços `forgotPassword` / `resetPassword` em `features/auth/services.ts` (ambos os apps).
  - MSW handlers para os 2 endpoints em ambos os apps (storefront e admin).
- **Testes**
  - 6 unit + 2 domain tests (`PasswordResetTests` + `CustomerPasswordResetDomainTests`) cobrindo: e-mail existente, e-mail desconhecido (silencioso), token válido troca hash, token errado falha, sem token falha, senha fraca falha, token de uso único (segundo uso bloqueia), domínio: sem senha não permite request, token expirado falha.
  - 5 integration tests (`AuthPasswordResetTests`): forgot 200 neutro, forgot persiste código no DB, fluxo completo (forgot → reset → login com nova senha + login com antiga falha), código errado 400, senha fraca 400.
  - 2 telas storefront com 7 testes RTL (forgot: rejeita e-mail inválido, mostra mensagem neutra + navega para reset; reset: divergência, senha fraca, sucesso, código inválido server-side).
  - 2 telas admin com 3 testes RTL (forgot + reset paridade).

### Endpoints novos
- `GET /api/products/skus?search=&page=&pageSize=` (AdminOnly)
- `POST /api/auth/forgot-password` (anônimo, resposta neutra)
- `POST /api/auth/reset-password` (anônimo)

### Arquivos criados
- **Backend**
  - `src/Store.Application/Auth/Commands/ForgotPasswordCommand.cs`
  - `src/Store.Application/Auth/Commands/ResetPasswordCommand.cs`
  - `src/Store.Application/Products/Dtos/SkuSuggestionDto.cs`
  - `src/Store.Application/Products/Queries/SearchSkuSuggestionsQuery.cs`
  - `src/Store.Infrastructure/Persistence/Migrations/20260529002948_AddCustomerPasswordReset.cs` (+ Designer)
- **Backend tests**
  - `tests/Store.UnitTests/Application/Auth/PasswordResetTests.cs`
  - `tests/Store.IntegrationTests/Api/AuthPasswordResetTests.cs`
- **Frontend storefront**
  - `frontend/storefront/src/pages/auth/ForgotPasswordPage.tsx` (+ test)
  - `frontend/storefront/src/pages/auth/ResetPasswordPage.tsx` (+ test)
- **Frontend admin**
  - `frontend/admin-panel/src/features/products/SkuCombobox.tsx` (+ test)
  - `frontend/admin-panel/src/pages/auth/ForgotPasswordPage.tsx`
  - `frontend/admin-panel/src/pages/auth/ResetPasswordPage.tsx`
  - `frontend/admin-panel/src/pages/auth/PasswordRecoveryPages.test.tsx`

### Arquivos alterados (resumo)
- **Backend**: `Customer.cs`, `Product.cs`, `CustomerConfiguration.cs`, `UpdateProductCommand.cs`, `IProductRepository.cs`, `ProductRepository.cs`, `ProductsController.cs`, `AuthController.cs`, `EmailTemplateSeed.cs`, + ajuste em testes (`ProductHandlerTests`, `ProductValidatorTests`, `ProductsEndpointsTests`).
- **Frontend storefront**: `routes/index.tsx`, `components/auth/LoginForm.tsx`, `features/auth/services.ts`, `tests/msw/handlers.ts`.
- **Frontend admin**: `routes/index.tsx`, `components/auth/LoginForm.tsx`, `features/auth/services.ts`, `features/products/services.ts`, `features/products/hooks.ts`, `features/products/ProductForm.tsx`, `features/products/schemas.ts`, `features/products/types.ts`, `features/coupons/types.ts`, `pages/coupons/CouponsPage.tsx`, `pages/coupons/CouponsPage.test.tsx`, `pages/coupons/CouponFormPage.tsx`, `tests/msw/handlers.ts`, `lib/queryKeys.ts`. Removidos: `SkuAutocompleteInput.tsx` (+ test).

### Riscos remanescentes
- `SearchBySkuAsync` carrega todos os produtos em memória antes de filtrar/paginar. Para catálogos acima de ~50k SKUs, migrar para SQL bruto com `ILike` sobre o nome + coluna `Sku`.
- Reset password não tem rate-limit no endpoint — adicional anti-abuse (envio repetido de e-mail) ficou fora do escopo.
- O `JsonStringEnumConverter` aceita tanto strings quanto números ao deserializar; o front passou a enviar string para o tipo do cupom. Se aparecer outro local enviando número, o backend aceita, mas a tipagem TS força string.

---

## BUGFIX SPRINT pós-QA manual (2026-05-28)

QA manual encontrou 6 bugs entre storefront, admin panel e backend. Sprint corrigiu todos com cobertura por testes.

### Bug 1 — Categoria desativada não desativava produtos
- **Backend** — `ActivateCategoryCommandHandler` e `DeactivateCategoryCommandHandler` agora chamam o novo `IProductRepository.ListByCategoryAsync` e propagam `Activate()`/`Deactivate()` para os produtos da categoria. Tudo na mesma `SaveChangesAsync` (1 transação).
- **Frontend (admin)** — `useActivateCategory`/`useDeactivateCategory` passam a invalidar também `queryKeys.products.all` para refletir o efeito cascata na UI.
- **Testes** — 3 testes unitários em `CategoryHandlerTests.cs` (deactivate propaga; activate só reativa inativos; categoria sem produtos não quebra) + 2 testes de integração ponta-a-ponta em `CategoriesEndpointsTests`.

### Bug 2 — SKU livre sem autocomplete
- **Backend** — Novo endpoint `GET /api/products/skus/search?term=&limit=` (AdminOnly), com `SearchProductSkusQuery` e implementação no repositório (load + filter in-memory; suficiente para autocomplete de admin).
- **Frontend (admin)** — Componente `SkuAutocompleteInput` (combobox com ARIA, debounce de 250 ms via efeito, lista de sugestões com badge "já cadastrado"). Hook `useSkuSuggestions` com `staleTime: 30s` e mínimo de 2 chars. Integrado ao `ProductForm` (somente create mode).
- **Testes** — 3 testes de componente (`SkuAutocompleteInput.test.tsx`) + handler MSW novo + 2 testes de integração (200 admin, 401 anon).

### Bug 3 — Falta confirmação de senha no checkout
- **Frontend (storefront)** — `guestCheckoutSchema` ganhou `confirmPassword` obrigatório + `refine` de igualdade. `CheckoutPage` adiciona o campo lado a lado com Senha. `useCheckout` agora propaga `input.confirmPassword ?? input.password` para o registerMutation.
- **Backend** — Sem mudança (validação de senha forte segue no register; ConfirmPassword fica só no frontend).
- **Testes** — 4 testes em `schemas.test.ts` (aceita iguais; rejeita vazio; rejeita divergente; ainda exige senha forte).

### Bug 4 — Cupom descontando errado
- **Backend** — Auditoria confirmou que `Coupon.CalculateDiscount` já clampa ao subtotal. Testes adicionados para os 4 cenários pedidos: percent, fixed, fixed > subtotal, fixed == subtotal, 100% e rounding de meio-real.
- **Frontend (storefront)** — `CartSummary` agora aplica `Math.min(discount, subtotal)` defensivamente e exibe o valor clamped na linha "−R$ ...". `CouponInput` mudou rótulo de "Novo total" para "Subtotal com desconto" + nota explícita ("o frete é somado depois") para evitar confusão.
- **Testes** — 2 novos testes em `CartSummary.test.tsx` (clamp quando coupon fixed > subtotal; coupon == subtotal).

### Bug 5 — Botão "Atualizar status" no acompanhamento do cliente
- **Frontend (storefront)** — Botão removido de `CheckoutSuccessPage`. Polling automático (refetchInterval enquanto Pending) cuida da atualização. "Tentar novamente" segue para o caso de Refused.
- **Testes** — 1 novo teste garantindo que `getByRole('button', { name: /^atualizar status$/i })` retorna nada.

### Bug 6 — Pagamento aprovado não marcava pedido como Paid
- **Backend** — `CreatePaymentCommandHandler` agora chama `order.MarkAsPaid()` na mesma transação após `payment.Approve()` (caminho síncrono do CreditCard). Os demais métodos seguem `Pending` → `SimulatePaymentApprovalCommand` (que já transicionava o pedido).
- **Testes** — 3 novos testes em `PaymentHandlerTests`: CreditCard aprovado → Order=Paid; CreditCard recusado → Order=AwaitingPayment; PIX → Order=AwaitingPayment + Payment=Pending. Refund e refused continuam cobertos pelos testes pré-existentes.

### Arquivos alterados
- **Backend**
  - `src/Store.Application/Abstractions/Persistence/IProductRepository.cs`
  - `src/Store.Application/Categories/Commands/ActivateCategoryCommand.cs`
  - `src/Store.Application/Categories/Commands/DeactivateCategoryCommand.cs`
  - `src/Store.Application/Payments/Commands/CreatePaymentCommand.cs`
  - `src/Store.Application/Products/Queries/SearchProductSkusQuery.cs` (novo)
  - `src/Store.Api/Controllers/ProductsController.cs`
  - `src/Store.Infrastructure/Persistence/Repositories/ProductRepository.cs`
- **Backend — testes**
  - `tests/Store.UnitTests/Application/Categories/CategoryHandlerTests.cs` (novo)
  - `tests/Store.UnitTests/Application/Payments/PaymentHandlerTests.cs`
  - `tests/Store.UnitTests/Domain/Coupons/CouponTests.cs`
  - `tests/Store.IntegrationTests/Api/CategoriesEndpointsTests.cs`
  - `tests/Store.IntegrationTests/Api/ProductsEndpointsTests.cs`
- **Frontend storefront**
  - `frontend/storefront/src/features/checkout/schemas.ts`
  - `frontend/storefront/src/features/checkout/schemas.test.ts`
  - `frontend/storefront/src/features/checkout/useCheckout.ts`
  - `frontend/storefront/src/pages/checkout/CheckoutPage.tsx`
  - `frontend/storefront/src/pages/checkout/CheckoutSuccessPage.tsx`
  - `frontend/storefront/src/pages/checkout/CheckoutSuccessPage.test.tsx`
  - `frontend/storefront/src/components/storefront/CartSummary.tsx`
  - `frontend/storefront/src/components/storefront/CartSummary.test.tsx`
  - `frontend/storefront/src/components/storefront/CouponInput.tsx`
- **Frontend admin**
  - `frontend/admin-panel/src/features/categories/hooks.ts`
  - `frontend/admin-panel/src/features/products/ProductForm.tsx`
  - `frontend/admin-panel/src/features/products/SkuAutocompleteInput.tsx` (novo)
  - `frontend/admin-panel/src/features/products/SkuAutocompleteInput.test.tsx` (novo)
  - `frontend/admin-panel/src/features/products/hooks.ts`
  - `frontend/admin-panel/src/features/products/services.ts`
  - `frontend/admin-panel/src/lib/queryKeys.ts`
  - `frontend/admin-panel/src/tests/msw/handlers.ts`

### Riscos remanescentes
- O endpoint `GET /api/products/skus/search` carrega todos os produtos em memória antes de filtrar. Para catálogos acima de ~50k SKUs é necessário migrar para SQL bruto (ILike sobre a coluna `Sku`) — fora do escopo desta sprint.
- Cascade categoria → produtos é unidirecional. Ativar manualmente um produto continua possível sem afetar a categoria (e vice-versa), porque a fase descreveu o efeito apenas no sentido categoria → produtos.
- A API que estava rodando em `localhost:5295` antes do bugfix continua viva com binário antigo. Para subir a versão corrigida basta restart (Ctrl+C + `dotnet run`).

---

## Fechamento da Fase 8 (2026-05-14)

A auditoria anterior (mesma data, mais cedo) identificou que a Fase 8 estava PARCIAL. Esta sessão completou o escopo mínimo aprovado:

### Entregue nesta sessão

- **`docs/authentication.md`** (novo) — JWT HS256, claims emitidas, perfis Admin/Customer, policies `AdminOnly`/`CustomerOrAdmin`, anti-IDOR com exemplo de código, `DevAuthController`, Swagger Bearer, env vars (`Jwt__Key/Issuer/Audience/ExpirationMinutes`), limitações atuais (sem login real, sem refresh, sem 2FA), próximos passos opcionais.
- **`docs/testing.md`** (novo) — estratégia piramidal, contagens (244 + 66 = 310), versões dos pacotes (xUnit 2.4.2, NSubstitute 5.3.0, FluentAssertions 6.12.1, Testcontainers.PostgreSql 3.10.0, Mvc.Testing 8.0.10), `PostgresFixture`, `CustomWebApplicationFactory`, `IntegrationCollection`, `AuthTokenHelper`, `IntegrationTestBase`, política de GUIDs únicos no lugar de Respawn, comandos para rodar e cuidados com Docker (8 itens).
- **`docs/decisions.md`** (novo) — 19 ADRs estilo `contexto → opções → escolha → consequências`: Clean Architecture, .NET 8, Postgres + EF Code First, sem MediatR, Mapster, FluentValidation no handler, NSubstitute, Testcontainers, GUIDs únicos, migration fora do startup, ForwardedHeaders opt-in, App Insights opt-in, Blob com provider switch, Key Vault apenas documentado, Service Bus deferido, Redis deferido, Value Objects, domínio rico, `coupon/preview` em Carts.
- **`.env.example`** (alterado) — linha 3 corrigida (`docs/AZURE.md` → `docs/cloud-azure.md`).
- **`02-CHECKLIST-GERAL.md`** (alterado) — Fase 8 marcada como CONCLUÍDA.
- **`10-FASE-8-DOCUMENTACAO-POLISH.md`** (alterado) — status final + escopo dos 7 docs + critérios de aceite todos marcados.
- **`99-PROGRESSO.md`** (este arquivo) — estado final do projeto.

### Não tocado (regras da sessão)

- `src/**` — nenhum arquivo alterado.
- `tests/**` — nenhum arquivo alterado.
- `Dockerfile`, `docker-compose.yml`, `Store.sln` — não modificados.
- Nenhum pacote NuGet adicionado.
- Git não inicializado.

---

## Resultado do build / testes (2026-05-14, sessão de fechamento)

### Build

```
Compilação com êxito.
    0 Aviso(s)
    0 Erro(s)
Tempo Decorrido 00:00:02.37
```

6/6 projetos: Domain, Application, Infrastructure, Api, UnitTests, IntegrationTests.

### Testes unitários

```
Aprovado!  – Com falha: 0, Aprovado: 244, Ignorado: 0, Total: 244, Duração: 264 ms
```

### Testes de integração

```
Aprovado!  – Com falha: 0, Aprovado: 66, Ignorado: 0, Total: 66, Duração: 6 s
```

Total: **310 testes verdes**.

---

## Histórico — Resumo por fase

| Fase | Descrição | Status | Notas |
|---|---|---|---|
| 1 | Base do Projeto | Concluída | Solution, 4 src + 2 tests, EF Core, Swagger, Health, Docker Compose |
| 2 | Domínio Rico | Concluída | Agregados Product/Category/Customer/Cart/Order/Payment/Coupon + 4 VOs |
| 3 | Application | Concluída | Commands/Queries/Handlers/Validators sem MediatR, Mapster, DI por reflexão |
| 4 | Infrastructure | Concluída (2026-05-10) | DbContext, 7 repos, UoW, ViaCep, Storage Local/Blob, Payment fake; migration `InitialCreate` aplicada num Postgres real |
| 5 | API | Concluída (2026-05-10) | 7 controllers + DevAuth + GlobalExceptionHandler + JWT + Swagger + CORS + ProblemDetails; 33 paths |
| 6 | Testes | Concluída (2026-05-12) | 244 unit + 66 integration verdes |
| 7 | Cloud/Azure | Concluída (2026-05-12) | App Service/Container Apps, SSL Postgres, Blob/Azurite, App Insights opt-in, CorrelationId, health checks cloud-ready; Service Bus/Redis deferidos; Key Vault documentado |
| 8 | Documentação e Polish | Concluída (2026-05-14) | README + 7 docs em `docs/` + `.env.example` consistente; build/testes finais verdes |

---

## Arquivos criados / modificados (panorama final)

```text
# Raiz
README.md                        — Fase 8
00-README-EXECUCAO.md            — plano original
01-CONTEXTO-GERAL.md             — plano original
02-CHECKLIST-GERAL.md            — atualizado em todas as fases; Fase 8 fechada em 2026-05-14
03-FASE-1-...md → 10-FASE-8-...md — atualizados ao fim de cada fase
99-PROGRESSO.md                   — atualizado ao fim de cada fase; estado final 2026-05-14
CLAUDE.md                         — instruções de execução
.env.example                      — Fase 7; typo corrigido na Fase 8
.gitignore, .dockerignore         — Fase 1
docker-compose.yml                — postgres + api + azurite (profile)
Dockerfile                        — multi-stage, EXPOSE 8080
Store.sln                         — solution com 6 projetos

# src/
src/Store.Domain/**               — agregados, VOs, eventos, exceptions
src/Store.Application/**          — commands, queries, handlers, validators, abstrações
src/Store.Infrastructure/**       — DbContext, configurations, 7 repos, UoW, ViaCep, Storage, Payment
src/Store.Api/**                  — controllers (7), Auth (Jwt, DevAuth, CurrentUser), ExceptionHandling, Middleware (CorrelationId), Settings, Program.cs, appsettings (Dev/Prod)

# tests/
tests/Store.UnitTests/**          — 244 testes (Domain + Application)
tests/Store.IntegrationTests/**   — 66 testes (Api + Persistence) + Infrastructure (PostgresFixture, CustomWebAppFactory, AuthTokenHelper, IntegrationTestBase, Fakes/ZipCode, IntegrationCollection)

# docs/
docs/architecture.md              — Fase 8
docs/database.md                  — Fase 8
docs/api.md                       — Fase 8
docs/authentication.md            — Fase 8 (sessão de fechamento)
docs/testing.md                   — Fase 8 (sessão de fechamento)
docs/decisions.md                 — Fase 8 (sessão de fechamento, 19 ADRs)
docs/cloud-azure.md               — Fase 7
```

---

## Pacotes NuGet (panorama final)

| Pacote | Versão | Projeto | Fase |
|---|---|---|---|
| `Microsoft.EntityFrameworkCore.Design` | 8.0.x | Store.Api | 1 |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 8.0.x | Store.Infrastructure | 1 |
| `Swashbuckle.AspNetCore` | 6.x | Store.Api | 1 |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 8.0.x | Store.Api | 5 |
| `FluentValidation.DependencyInjectionExtensions` | 11.x | Store.Application | 3 |
| `Mapster` | 7.x | Store.Application | 3 |
| `Serilog.AspNetCore` | 8.x | Store.Api | 1 |
| `AspNetCore.HealthChecks.NpgSql` | 8.x | Store.Api | 1 |
| `Azure.Storage.Blobs` | 12.x | Store.Infrastructure | 4 |
| `Microsoft.ApplicationInsights.AspNetCore` | 2.22.0 | Store.Api | 7 |
| `AspNetCore.HealthChecks.Azure.Storage.Blobs` | 8.0.1 | Store.Api | 7 |
| `xunit`, `xunit.runner.visualstudio` | 2.4.2 / 2.4.5 | tests | 1/6 |
| `FluentAssertions` | 6.12.1 | tests | 6 |
| `NSubstitute` | 5.3.0 | UnitTests | 6 |
| `Microsoft.AspNetCore.Mvc.Testing` | 8.0.10 | IntegrationTests | 6 |
| `Testcontainers.PostgreSql` | 3.10.0 | IntegrationTests | 6 |
| `coverlet.collector` | 6.0.0 | tests | 6 |

**Nenhum pacote adicionado na Fase 8.** Detalhes em `docs/decisions.md`.

---

## Variáveis de ambiente (matriz)

| Variável | Obrigatória? | Origem | Exemplo |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | sim | App Service / Container Apps | `Production` |
| `ASPNETCORE_URLS` | sim | App Service / Container Apps | `http://+:8080` |
| `WEBSITES_PORT` | App Service container | App Service config | `8080` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | recomendado | App config | `true` |
| `ConnectionStrings__DefaultConnection` | sim | Key Vault | `...SslMode=Require...` |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpirationMinutes` | sim/parcial | Key Vault / App config | — |
| `Cors__AllowedOrigins__0..N` | sim em prod | App config | `https://meu-front.exemplo.com` |
| `Storage__Provider` | sim | App config | `AzureBlob` |
| `Storage__AzureConnectionString` | sim em prod | Key Vault | `DefaultEndpointsProtocol=...` |
| `Storage__AzureContainer` / `Storage__PublicBaseUrl` | opcional | App config | — |
| `ApplicationInsights__ConnectionString` / `APPLICATIONINSIGHTS_CONNECTION_STRING` | opcional | App Insights | `InstrumentationKey=...` |
| `Shipping__*`, `PaymentGateway__Mode`, `ViaCep__*` | opcional | App config (com defaults) | — |

Detalhamento completo em `docs/cloud-azure.md` seção 2 e em `docs/authentication.md`.

---

## Comandos executados (sessão de fechamento 2026-05-14)

```bash
dotnet build Store.sln --nologo
# → 0 erros, 0 avisos, 6/6 projetos, ~2,4 s

dotnet test tests/Store.UnitTests/Store.UnitTests.csproj --nologo
# → 244 / 244 verdes, 264 ms

dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj --nologo
# → 66 / 66 verdes, ~6 s
```

Observação ambiental: pacote `dotnet` do Ubuntu 24.04 tem host (`/usr/lib/dotnet`) e SDK (`/usr/share/dotnet`) em paths separados, o que impede o binário default de encontrar SDKs. Workaround montado em `/tmp/dotnet-fix` com links simbólicos — apenas para esta sessão; nenhuma mudança no repositório.

---

## Pendências importantes (panorama final)

- [x] Criar solution.
- [x] Criar projetos.
- [x] Configurar Docker.
- [x] Configurar PostgreSQL.
- [x] Configurar EF Core.
- [x] Criar Domínio (Fase 2).
- [x] Criar Application (Fase 3).
- [x] Criar Infrastructure (Fase 4).
- [x] Criar API (Fase 5).
- [x] Criar Testes (Fase 6).
- [x] Preparar Cloud/Azure (Fase 7).
- [x] Documentação e Polish (Fase 8 — fechada em 2026-05-14).

**Todas as 8 fases do plano original concluídas.**

---

## Recomendações opcionais futuras (não implementar agora)

Listadas em `10-FASE-8-DOCUMENTACAO-POLISH.md` e `docs/decisions.md`. Resumo:

### Polish técnico
1. Inicializar repositório git e fazer commit inicial.
2. Adicionar `.editorconfig` + rodar `dotnet format`.
3. Passagem dedicada de revisão de código morto.

### CI/CD e operação
4. Workflow GitHub Actions: `dotnet restore + build + test` em PR e push para `main`.
5. Workflow separado para Docker build + push (ACR) quando deploy real for habilitado.
6. IaC mínimo (Bicep ou Terraform) — App Service Plan + App Service for Linux Container, Azure Database for PostgreSQL Flexible Server, Storage Account com container `uploads`, Key Vault, Application Insights.
7. Pipeline de migration: `dotnet ef database update` antes do rollout (gate no CD).

### Funcionalidades de auth
8. `/api/auth/login` real com password hashing (`PasswordHasher<TUser>` ou Argon2).
9. Refresh tokens persistidos (tabela própria) com rotação e revogação.
10. Integração com Azure AD / Entra ID / Auth0 / IdentityServer (JWKS, RS256).
11. 2FA / MFA opt-in.
12. Password reset / e-mail de verificação.

### Domínio / integrações
13. Publicar Domain Events como Integration Events via Azure Service Bus (ADR-015 lista candidatos: `OrderCreated`, `PaymentApproved`, `StockChanged`).
14. Cache de leitura (Redis) para Categorias / Produto por ID (ADR-016).
15. Webhook outbound para confirmação de pagamento.
16. Idempotência em `POST` (header `Idempotency-Key`).

### Qualidade
17. Testes de carga (k6 ou NBomber).
18. Mutation testing (Stryker.NET).
19. Snapshot testing do Swagger (verificar contrato estável entre PRs).
20. Cobertura mínima configurada no CI (coverlet → Codecov ou similar).

Nenhuma destas recomendações é necessária para considerar o projeto concluído.

---

## Prompt para retomar (caso uma evolução opcional seja priorizada)

```text
Leia 99-PROGRESSO.md e identifique qual evolução opcional foi pedida (lista em "Recomendações opcionais futuras").

Antes de implementar:
1. Confirme exatamente quais arquivos vão mudar ou ser criados.
2. Identifique se a mudança afeta src/ ou só infra/docs/CI.
3. Estime risco (testes podem ficar vermelhos? algum pacote novo?).
4. Aguarde aprovação.

Depois:
- Implementar com escopo mínimo.
- Rodar dotnet build + dotnet test.
- Atualizar este arquivo com o que foi entregue.
```

---

## Prompt para atualizar este arquivo

```text
Atualize o arquivo 99-PROGRESSO.md com:
1. Fase atual
2. Tarefas concluídas
3. Tarefas pendentes
4. Arquivos criados/modificados
5. Comandos executados
6. Resultado do build
7. Resultado dos testes, se executados
8. Resultado da subida da API, se verificada
9. Problemas encontrados
10. Decisões técnicas tomadas
11. Próximos passos
```

---

## Sprint Correções + Auditoria (2026-06-25)

Branch `fix/correcoes-auditoria`. Detalhes completos em `docs/RELATORIO-CORRECOES-AUDITORIA.md`.

- **#3 Login admin inativo:** estado "inativo" revelado só após senha correta → 403 `account_inactive` (sem enumeração). `d52d287`.
- **#1 Upload timeout:** limite 5→15 MB (base/Dev/Prod), storage timeout 15→60s, logs estruturados. `7a82cc1`.
- **#5 Emissão de NF:** exige NF válida (não cancelada) antes de `InvoiceIssued` → 409. `3ce4f43`.
- **#2 Busca de pedido:** `GET /api/orders/lookup` (número/nome/email) para autocomplete. `5957784`.
- **#6 Produtos:** regras obrigatórias auditadas/cobertas; +4 testes (SKU editável/restore). `9a426cb`.
- **#4 MFA/2FA TOTP:** feature nova (RFC 6238) — setup/confirm/disable + desafio no login + backup codes + mensagens específicas. Migração `AddAdminTwoFactor`. `deb648a`.
- Testes: 821 unit + 313 integração verdes.
- **Atenção produção:** cifrar `TwoFactorSecret`; app não auto-migra (rodar `dotnet ef database update` no deploy).

---

## Integração Melhor Envio (ADR-054, 2026-07-02)

Provider logístico real (cotação + etiqueta + rastreio + cancelamento) plugado nas abstrações de frete existentes, atrás de feature flag. Docs detalhadas em `docs/melhor-envio/` (PLANO/EXECUTADO/MELHORIAS-FUTURAS).

- **Fase 1** — `MelhorEnvioOptions` + flag `Shipping.MelhorEnvioEnabled` (default ON) + appsettings sandbox.
- **Fase 2** — OAuth conta única: `ISecretProtector`/`AesGcmSecretProtector` (cripto AES-GCM), `MelhorEnvioCredential` (tokens cifrados) + migration `AddMelhorEnvioCredential` aplicada, `MelhorEnvioAuthService` (state assinado, refresh-ahead), `MelhorEnvioController`. RBAC `View/ManageIntegrations`.
- **Fase 3** — cotação `MelhorEnvioShippingService` + `ShippingServiceSelector` (por flag) por dentro do `ResilientShippingService`.
- **Fase 4** — etiqueta `MelhorEnvioShippingProvider` (cart→checkout→generate; cancel) + `ShippingProviderSelector` + job diário de refresh no Worker. Cadeia de frete Singleton→Scoped.
- **Fase 5** — Admin: tela Integrações→Melhor Envio (status/conectar/desconectar).
- **Fase 6** — Storefront: `ShippingPreview` exibe transportadora/serviço.
- **Fase 7** — testes de integração (host real + stub HTTP): controller/RBAC/state + happy-path OAuth completo.
- **Testes finais:** unit **886** + integração **320** + admin **170** + storefront **237** — todos verdes.
- **Atenção produção:** definir env vars `MelhorEnvio__ClientId`/`__ClientSecret`/`__Sender:*` e `SecretProtection__Key` (32 bytes Base64); registrar o app no painel Melhor Envio (sandbox→homologação com URL de callback fixa); rodar `dotnet ef database update` no deploy.

---

## Débitos técnicos — telefone nullable + Order.UpdatedAt (2026-07-24)

Card `[FIX] Débitos técnicos e de documentação`. Planejamento e artefatos em
`docs/features/fixes/debitos_tecnicos/` (reunião de alinhamento + 4 artefatos + scrum board).
Mudanças subtrativas e retrocompatíveis; nenhum pedido histórico foi tocado; sem VO novo (veto CTO).

- **Telefone opcional (`Customer.Phone` → `string?`):** `SetPhone(string?)` aceita ausência (vazio→null)
  mas mantém a validação de formato quando preenchido (opcional ≠ inválido). Construtor com telefone
  opcional; `Anonymize()` grava `null` em vez do placeholder `"00000000000"`. Validators dos 3 commands
  (`CreateCustomerCommand`, `UpdateCustomerCommand`, `RegisterCommand`) usam `.When(preenchido)`.
- **Migration `MakeCustomerPhoneNullable`:** `DROP NOT NULL` (metadados, sem lock perceptível) +
  `DROP DEFAULT` (remove o `''` herdado de `AddCustomerPhone`) + normalização `UPDATE '' → NULL`.
  `Down` seguro (backfill `NULL → ''` antes de reaplicar `NOT NULL`).
- **`Order.UpdatedAt` no contrato:** adicionado a `OrderDto` e `OrderSummaryDto` (mapeamento Mapster com
  `SpecifyKind(Utc)`, igual ao `CreatedAt`). A propriedade já existia/persistia — foi só exposição.
  Adição retrocompatível.
- **Contrato de cliente alinhado:** `CustomerDto.Phone` e `CustomerSummaryDto.Phone` → `string?`;
  `UpdateCustomerRequest.Phone` → `string?`.
- **Código morto:** `OrderStatus.Refunded` **mantido** (compat. `OrderStatusHistory`, documentado). O
  endpoint `POST /orders/{id}/refund` (`RefundOrderCommand`) **continua vivo** — nada removido no olho.
- **Testes:** `Constructor_WithoutPhone_SetsNull`, `SetPhone_EmptyOrNull_ClearsToNull` (Theory) e o teste de
  integração invertido para `RegisterCustomer_WithoutPhone_Returns201` + `RegisterCustomer_InvalidPhone_Returns400`.
- **Verificação:** `dotnet build` 0 erros/0 avisos; **889 testes unitários** + **321 de integração**
  (Testcontainers) verdes. Migration aplicada no banco de dev e conferida: `Phone` `is_nullable=YES`,
  sem `column_default`, `0` linhas com `Phone=''`.
- **Atenção produção:** rodar `dotnet ef database update` no deploy para aplicar `MakeCustomerPhoneNullable`.
- **Débito pré-existente CORRIGIDO na mesma sessão:** 8 avisos `CS8618` no ctor privado de
  `OrderAddressSnapshot` — resolvidos inicializando as props não-anuláveis com `null!` (padrão do
  `CustomerSnapshot`). Clean build 0 avisos.
