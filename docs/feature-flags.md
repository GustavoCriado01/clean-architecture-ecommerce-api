# Feature Flags e Kill Switch Operacional (ADR-046)

Permite **ligar/desligar comportamentos críticos do e-commerce em runtime, pelo Admin, sem deploy**.
Pensado para reagir a incidentes: gateway de pagamento instável, provider de frete fora do ar,
logística indisponível.

## Flag operacional × configuração técnica

- **Flag operacional** (este documento): chave booleana de OPERAÇÃO (ex.: "criar envio automático?"),
  com categoria, criticidade, auditoria e — quando crítica — motivo obrigatório. Persistida em banco,
  alterável pelo Admin.
- **Configuração técnica** (`appsettings`): timeouts, chaves, modos de provider, crons. Continua em
  `appsettings` e exige deploy/restart.

## Arquitetura

- **`FeatureFlag`** (tabela `FeatureFlags`): `Key` (único), `Name`, `Description`, `Category`,
  `IsEnabled`, `DefaultValue`, `IsCritical`, `RequiresReasonToChange`, `LastChanged*`.
- **`FeatureFlagCatalog`** (código): fonte canônica de nome/descrição/categoria/**default** (espelha o
  appsettings de bootstrap) e marca o que é **público** (exposto à Store).
- **`IFeatureFlagService`** (singleton): lê com **cache em memória (TTL 30s)** — snapshot imutável,
  resolve o repositório (scoped) por demanda. **Default seguro**: flag ausente ou banco indisponível →
  default do catálogo. Nunca desliga checkout nem liga algo perigoso silenciosamente.
- **Seeder idempotente** no startup (`FeatureFlagSeedHostedService`): cria as flags ausentes e sincroniza
  metadados de catálogo **sem** tocar no valor operacional definido pelo Admin.
- **Propagação API × Worker**: cada processo tem seu cache; alterações propagam em ≤ TTL (30s). Realtime
  está fora de escopo na v1.

## Os 3 kill switches integrados (v1)

### 1. Desativar pagamento
Flags: `Payments.Enabled`, `Payments.FastCheckoutEnabled` (esta é, na v1, o kill switch da etapa de
pagamento do checkout). Desligadas → `CreatePaymentCommand` lança `FeatureDisabledException` → **409
`feature_disabled`** com mensagem *"Pagamento temporariamente indisponível. Tente novamente mais tarde."*
A Store mostra o aviso e **desabilita** o botão "Confirmar pedido". O backend é a barreira real.

### 2. Desativar integração de frete
Flags: `Shipping.QuoteProviderEnabled`, `Shipping.FallbackEstimatedQuoteEnabled`. Em
`ResilientShippingService`:
- `QuoteProviderEnabled=false` → **não chama** o provider externo;
  - com fallback permitido → usa **frete estimado** (`ShippingSnapshot.Source = Estimated`);
  - sem fallback → bloqueia a cotação (409 `feature_disabled`, "cotação temporariamente indisponível").
- O fallback automático por falha/timeout também respeita `FallbackEstimatedQuoteEnabled`.

### 3. Desativar envio automático
Flags: `Shipping.AutomaticShipmentCreationEnabled` (+ `Shipping.ShipmentCreationEnabled`, preparada).
Desligada → `PaymentApprovalService` **não cria** o frete ao aprovar o pagamento; abre uma
`OrderOperationalIssue` (`AutomaticShipmentDisabled`, severidade baixa, **informativa** — não é erro
técnico) para o pedido aguardar ação manual. O Worker de retry de frete **não insiste**.

## Kill switch × erro técnico

- **Kill switch ativo** (intencional): sem retry, sem issue de falha, sem spam. Flag crítica desligada →
  `OperationalAlert` `FeatureFlagDisabled:{key}` (Warning); **religar resolve o alerta** automaticamente.
- **Erro técnico**: tentou executar e falhou → retry/issue/alerta conforme as regras existentes (ADR-034/039).

## Catálogo de flags da v1

| Chave | Categoria | Crítica | Pública | Efetiva na v1 (ADR-048) |
|---|---|---|---|---|
| `Payments.Enabled` | Pagamento | sim | sim | **sim** |
| `Payments.FastCheckoutEnabled` | Pagamento | sim | sim | **sim** |
| `Payments.RefundsEnabled` | Pagamento | sim | não | **Planejada** |
| `Shipping.QuoteProviderEnabled` | Frete | sim | sim | **sim** |
| `Shipping.FallbackEstimatedQuoteEnabled` | Frete | não | sim | **sim** |
| `Shipping.AutomaticShipmentCreationEnabled` | Frete | sim | não | **sim** |
| `Shipping.ShipmentCreationEnabled` | Frete | sim | não | **Planejada** |
| `Emails.Enabled` / `TransactionalEnabled` / `AbandonedCartEnabled` / `AutomaticSendingEnabled` | E-mails | não | não | **Planejada** |
| `Jobs.AbandonedCartRecoveryEnabled` / `ConsistencyCheckEnabled` / `OperationalAlertsDetectionEnabled` / `FinancialReconciliationDailyEnabled` / `IdempotencyCleanupEnabled` | Jobs | não | não | **sim** (job pula quando off) |
| `Store.CheckoutEnabled` | Loja | sim | sim | **sim** |
| `Store.CartEnabled` | Loja | não | sim | **sim** |
| `Store.MaintenanceModeEnabled` | Loja | sim | sim | **sim** |

> "Default = true" para um kill switch = **operação normal (ligado)**. Exceção: `Store.MaintenanceModeEnabled`,
> cujo "true" = manutenção ATIVA (default false).

> **ADR-048 — flag efetiva × planejada.** Flags **Planejada** existem no catálogo mas **não têm efeito real**
> nesta versão. O catálogo as marca (`NotYetEffective`/`IsImplemented`), o DTO expõe `isImplemented` e o
> Admin as mostra como **"Planejada"** (toggle desabilitado); o backend **rejeita** alterá-las
> (`feature_not_implemented`). Princípio: nunca expor um botão que aparenta desligar algo sem fazer nada.
> As flags `Store.*` e `Jobs.*` foram **cabeadas de verdade** nesta fase (barreira de checkout/carrinho no
> backend + UX no storefront; cada job checa sua flag e pula quando desligada).

## Endpoints

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/admin/feature-flags` | ViewFeatureFlags (Admin+Auditor) | Lista todas as flags. |
| GET | `/api/admin/feature-flags/{key}` | ViewFeatureFlags | Detalhe (404 se desconhecida). |
| PUT | `/api/admin/feature-flags/{key}` | ManageFeatureFlags (só Administrator) | Body `{ isEnabled, reason? }`. Crítica exige motivo. |
| GET | `/api/store-settings/public` | Anônimo | Inclui o bloco `operational` (apenas flags públicas). |

## Admin / Store / RBAC / Auditoria

- **Admin** — tela "Controles Operacionais": flags agrupadas por categoria, badge "Crítica", motivo
  obrigatório em crítica, último autor/data, anti-duplo-clique, RBAC.
- **Store** — consome só o bloco `operational` público; esconde/desabilita pagamento quando off; usa frete
  estimado/erro conforme as flags. **Nunca** recebe a lista interna de flags.
- **RBAC** — `ViewFeatureFlags` (Administrator + Auditor) / `ManageFeatureFlags` (só Administrator).
- **Auditoria** — toda alteração gera `AdminAuditLog` (`FeatureFlagChanged`) com valor anterior→novo,
  admin, motivo, categoria. Sem dados sensíveis.

## Cuidados com flags perigosas

- **Webhook de pagamento NÃO tem kill switch na v1.** Desligar o processamento sem uma estratégia robusta
  de armazenamento/reprocessamento pode causar divergência financeira. Segue apenas em
  `Resilience.PaymentWebhookEnabled` (appsettings) e não aparece no painel.
- Flags de pagamento/checkout são críticas: o default seguro mantém a operação ligada mesmo se o banco
  de flags estiver indisponível.

## Limitações da v1 (preparado para evoluir)

Flags por usuário/percentual/tenant, A/B testing, remote config externo (LaunchDarkly/Unleash),
aprovação em duas pessoas, agendamento de flag, histórico visual completo, realtime/websocket, kill
switch de webhook. Os jobs com `Enabled` em appsettings têm flags **preparadas** mas ainda lêem o
appsettings (default/bootstrap) — a unificação completa é evolução futura.
