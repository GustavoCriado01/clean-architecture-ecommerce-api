# Resiliência Operacional

Como o sistema trata estados inconsistentes do fluxo de pedido/pagamento/frete
(ADR-034/035/036). O objetivo é parecer — e operar como — um produto comercial:
nada de pedido sem estoque, envio indevido, oversell ou cobrança sem estorno.

## Princípio central

> **Pagamento aprovado tardiamente NÃO reabre o pedido.**

Quando um pagamento é aprovado depois de o pedido ter sido cancelado/expirado, ou
depois de a reserva de estoque ter sido liberada, o sistema **não** reabre o pedido,
**não** consome estoque e **não** cria frete. Em vez disso:

1. marca o pagamento como `LateApproved`;
2. abre uma `OrderOperationalIssue` (inconsistência operacional);
3. tenta **estorno automático** (se `Resilience:AutoRefundEnabled` e o provider suportar);
4. se o estorno falhar/indisponível → **revisão manual** no Admin.

Reabrir automaticamente geraria overselling, envio indevido, problema fiscal e má UX.

## Entidades

| Entidade | Papel | Não confundir com |
|---|---|---|
| `OrderOperationalIssue` | Inconsistência **operacional** do fluxo (fila de trabalho da operação) | `AdminAuditLog` (ação do admin), `InventoryMovement` (estoque) |
| `Shipment` | Frete de um pedido, com ciclo de vida próprio | `IShippingService` (só calcula custo) |
| `ProcessedExternalEvent` | Idempotência de webhooks (`provider`+`eventId` único) | — |

## Máquina de estados

### Pedido (`OrderStatus`)
`Created → AwaitingPayment → Paid → Preparing → (AwaitingInvoice → InvoiceIssued) → Shipped → Delivered`
Ramos de resiliência: `AwaitingPayment → Expired`; `Created/AwaitingPayment → Failed`;
`Paid/Preparing → RequiresManualReview` (sai só por ação manual: retomar ou cancelar).
Proibido: `Cancelled/Expired → Paid`, `Delivered → Cancelled`, `Shipped → Cancelled` simples.

### Pagamento (`PaymentStatus`)
`Pending → Approved → (RefundPending →) Refunded`. Resiliência: `Pending → LateApproved`;
`RefundPending → RefundFailed → RefundPending|Refunded|RequiresManualReview`.
Estorno deixou de ser "infalível": `BeginRefund → ConfirmRefund | FailRefund`.

### Frete (`ShipmentStatus`)
`NotRequested → PendingCreation → Created → (LabelGenerated →) Shipped → Delivered`.
Falhas: `CreationFailed` (retry/revisão), `CancelRequested → Cancelled | CancelFailed`,
`RequiresManualReview`.

## Cenários cobertos

| Cenário | Comportamento |
|---|---|
| Pgto aprovado, pedido ativo, reserva válida | Consome reserva, paga, cria frete, e-mail de confirmação |
| Pgto aprovado após cancelamento | NÃO reabre; issue `PaymentApprovedAfterCancellation`; estorno automático |
| Pgto aprovado após reserva expirada | NÃO consome estoque; issue `PaymentApprovedAfterReservationExpired`; estorno |
| Webhook duplicado | No-op idempotente (`ProcessedExternalEvent`) |
| Webhook fora de ordem | Não regride status; issue `PaymentWebhookOutOfOrder` |
| Pago mas frete falhou | Pedido **permanece pago**; issue `ShipmentCreationFailedAfterPayment`; Worker retenta; revisão manual ao esgotar |
| Frete criado, pedido cancelado | Cancela frete no provider; falha → issue `ShipmentCancelFailed` |
| Reembolso falhou | Pagamento `RefundFailed`; issue `RefundFailed`; revisão/retry |
| Pedido enviado | Não permite cancelamento simples (barrado no domínio) |
| Provider fora do ar | Tentativa marcada falha/retryável; Worker retenta; Admin vê pendência |

## Idempotência

Garantida para webhooks de pagamento via `(Provider, ProviderEventId)` único +
`IIdempotencyGuard` (registro na mesma transação do efeito). Pagamento guarda
`ExternalPaymentId` para reconciliação/estorno.

## Admin

Tela **Problemas Operacionais** (`/operational-issues`) + endpoints
`/api/admin/operational-issues` (`View/ManageOperationalIssues`, RBAC). Permite
listar/filtrar (status, severidade, tipo), abrir detalhe (com links para pedido/
pagamento), **resolver**, **ignorar** e **tentar novamente** (reprocessar frete,
re-tentar estorno). Toda ação manual gera `AdminAuditLog`.

## Worker (Hangfire)

| Job | Cron | Função |
|---|---|---|
| `expire-awaiting-payment-orders` | `*/5 * * * *` | Expira pedidos sem pagamento (libera reservas) |
| `retry-shipment-creation` | `*/5 * * * *` | Reprocessa fretes `PendingCreation`/`CreationFailed` |
| `retry-failed-refunds` | `*/10 * * * *` | Re-tenta estornos pendentes/falhos de issues abertas |
| `detect-stuck-orders` | `0 * * * *` | Abre issue `OrderStuck` para pedidos presos |

Todos idempotentes, com limite de tentativas (`Resilience:*MaxRetries`) e sem
alterar estados terminais.

## Configuração (`Resilience`)

```jsonc
"Resilience": {
  "AutoRefundEnabled": true,            // estorno automático quando seguro
  "OrderPaymentExpirationMinutes": 30,  // timeout de AwaitingPayment
  "ShipmentCreationMaxRetries": 5,
  "ShipmentCancelMaxRetries": 5,
  "RefundMaxRetries": 5,
  "StuckOrderThresholdHours": 48,
  "PaymentWebhookEnabled": false        // liga POST /api/payments/webhook
}
```
Provider fake configurável para testar falhas:
`PaymentGateway:RefundMode` (`AlwaysSucceed|AlwaysFail|Random`) e
`ShippingProvider:Mode` (`AlwaysSucceed|CreationFails|CancelFails|Random`).

## Fora de escopo (preparado para evoluir)

Reabertura manual/automática de pedido, cancelamento/devolução parcial, logística
reversa, multi-CD, split/pagamento parcial, saga/outbox completa, motor de workflow
editável. A arquitetura (agregados + máquina de estados + issues) já comporta.

## Histórico do pedido (ADR-037)

As telas/issues exibem dados **históricos** do pedido (snapshots da compra), não o estado
atual de produto/cliente/endereço. Uma issue antiga continua compreensível mesmo se o
produto for renomeado/removido.

## Central de Alertas Operacionais (ADR-041)

Visão **acionável e sem ruído** do que precisa de atenção agora, sem ler logs técnicos
nem o dashboard do Hangfire. Não é observabilidade avançada — é uma central interna,
deduplicada, com ações de operação.

- **Entidade `OperationalAlert`** — `Type` (20 tipos: `OrderStuck`, `ShipmentCreationFailed`,
  `RefundFailed`, `PaymentReconciliationRequired`, `IntegrationCircuitOpen`, `JobRepeatedFailure`,
  `LowStock`/`OutOfStock`, `EmailDeliveryFailure`, `OperationalIssueOpen`…), `Severity`
  (Info/Warning/Critical), `Status` (Open→Acknowledged→Resolved/Ignored), `DedupKey`,
  `OccurrenceCount`, referências opcionais (pedido/pagamento/frete/issue/job/provider).
- **Dedup + reopen** — índice único parcial sobre alertas ativos. Mesma `DedupKey` ativa →
  incrementa ocorrência (severidade só **escala para cima**); terminal recente (< **120 min**,
  `OperationalAlerts:ReopenCooldownMinutes`) → reabre; senão cria novo. Sem spam.
- **Espelho de issue (1:1)** — toda `OrderOperationalIssue` aberta vira um alerta
  `OperationalIssueOpen` (severidade derivada). Resolver/ignorar o alerta **não** mexe na issue;
  issue terminal → alerta auto-resolvido. A issue continua sendo o *problema*; o alerta é a *notificação*.
- **Fontes** — job `detect-operational-alerts` (cron `*/15`) varre o banco; `ResilienceExecutor`
  levanta `IntegrationCircuitOpen` ao abrir o circuito; `JobFailureAlertFilter` (Hangfire) levanta
  `JobRepeatedFailure`. Detecção tolerante a falhas (save por item + `DiscardChanges`).
- **RBAC** — leitura `ViewOperationalAlerts` (Support/Finance/Logistics, **não** Auditor); ações
  `ManageOperationalAlerts` (**só Administrator** na v1). Toda ação manual gera `AdminAuditLog`.
- **UI** — `api/admin/operational-alerts` (lista/summary/detalhe/acknowledge/resolve/ignore);
  Central no Admin + **card simples no Dashboard** (críticos abertos / abertos / novos 24h).

Configuração em `OperationalAlerts` (`appsettings.json`): `Enabled`, `DetectionJobCron`,
`ReopenCooldownMinutes`, `LowStockThreshold`, `JobFailureThreshold`, thresholds de
`OrderStuck` por status, etc.

## Reconciliação Financeira / Fechamento (ADR-042)

Área Admin **Financeiro → Reconciliação** que compara o que a loja registrou com o que o
**gateway confirmou/liquidou** por período — respondendo "quanto vendemos, quanto o gateway
confirmou, quanto recebemos líquido, quanto foi taxa, o que diverge". **Não confundir** com a
reconciliação de cobrança incerta (ADR-039, por pagamento).

- **Fluxo:** o Financeiro escolhe um período e clica em **Executar reconciliação** → cria um
  `FinancialReconciliationRun` que compara a fonte interna (pagamentos) com a externa (extrato do
  gateway via `IPaymentReconciliationProvider`). Apenas **divergências** viram itens; conciliados
  entram só nos totais.
- **Taxa ≠ erro:** os cards separam bruto interno, bruto/líquido do gateway, taxas, estornado e
  **diferença bruta/líquida**. Diferença explicada por taxa não é divergência.
- **Divergências:** valor, status, faltante no gateway/interno, taxa, estorno, chargeback,
  pendência antiga, duplicidade, aprovação tardia. Cada uma tem severidade; críticas geram
  `OperationalAlert`; as que impactam o pedido geram `OrderOperationalIssue`.
- **Ações (Admin/Financeiro):** marcar revisada, ignorar, resolver (com nota) — auditadas. Sem
  ajuste contábil automático na v1.
- **Provider:** `Fake` na v1 (deriva o extrato dos pagamentos internos + taxa configurável e
  cenários de teste). **Mercado Pago real** é evolução — basta implementar `IPaymentReconciliationProvider`.
- **Job diário** (`financial-reconciliation-daily`): fecha o dia anterior; **desabilitado por padrão**
  (`FinancialReconciliation:DailyJob:Enabled=true` para ligar). Idempotente por período/provider.

Configuração em `FinancialReconciliation` (`appsettings.json`): `DefaultProvider`,
`AmountToleranceCents`, `PendingGraceMinutes`, `MissingInProviderCriticalMinutes`,
`PersistMatchedItems`, `DailyJob` (`Enabled`/`Cron`/`Provider`), `Fake` (`FeePercent`/`FixedFee`/`Scenario`).

## Job diário de consistência (ADR-043)

`DailyConsistencyCheckJob` (`daily-consistency-check`, `0 3 * * *`) é a **rede de segurança**
diária: reexecuta rotinas idempotentes (catch-all) e detecta/escala inconsistências que
escaparam dos jobs rápidos (5–15 min). **Não substitui** os jobs frequentes nem reimplementa
lógica — orquestra serviços idempotentes existentes. Cada inconsistência é classificada em
`NoOp / AutoFixed / IssueCreated / AlertCreated / RetryScheduled / ManualReviewRequired / Failed`
e o resumo é logado com `runId` (sem tabela na v1).

**Princípio:** auto-corrige **apenas o determinístico e seguro**; dinheiro, gateway, frete real,
estoque incerto ou ambiguidade → `OrderOperationalIssue` + `OperationalAlert` (`Source="ConsistencyCheck"`),
**nunca** correção automática. Nunca cobra, baixa estoque, aprova pagamento ou cria frete em
duplicidade, e **nunca reabre pedido cancelado**.

| # | Inconsistência | Ação |
|---|---|---|
| R1 | Pedido `AwaitingPayment` vencido | **AutoFixed** — expira + libera reserva (catch-all) |
| R3 | Reserva vencida ativa | **AutoFixed** — expira reserva (catch-all) |
| R5/R6 | Frete `PendingCreation`/`CreationFailed` | **RetryScheduled** — retry idempotente (flag) |
| R7 | `RefundPending` antigo com issue | **RetryScheduled** — retry de estorno (flag) |
| R9 | `PaymentReconciliationRequired` | **AutoFixed** — reconcilia via provider (flag) |
| R2 | Reserva órfã em pedido terminal | **AutoFixed** — libera reserva + movimento |
| R10 | Pedido cancelado/expirado com pagamento aprovado | **ManualReviewRequired** — issue (não reabre) |
| R11 | Pagamento aprovado duplicado | **ManualReviewRequired** — issue + alerta crítico |
| R12 | Reserva consumida sem `InventoryMovement` | **ManualReviewRequired** — issue + alerta (**sem** correção retroativa) |
| R15 | Pedido em `RequiresManualReview` parado | **AlertCreated** — alerta de acompanhamento |
| R13/R14 | Issue aberta sem alerta ativo | **AlertCreated** — garante alerta correspondente |
| — | Falha numa correção segura | **Failed** — alerta `ConsistencyAutoFixFailure` |

**DryRun** (`ConsistencyCheck:DryRun=true`): detecta, conta e loga sem mutar estado nem criar
issue/alerta (catch-all pulado) — útil para validar em produção antes de ligar.
**Idempotência**: status guards + dedup de issue/alerta + `InventoryMovement.DedupKey` + `xmin`.

Configuração em `ConsistencyCheck` (`appsettings.json`): `Enabled`, `Cron`, `BatchSize`,
`MaxAutoFixPerRun`, `DryRun`, `RetryShipmentsInDailyJob`, `RetryRefundsInDailyJob`,
`ReconcilePaymentsInDailyJob`, `PaidWithoutShipmentMinutes`, `RequiresManualReviewHours`.
Execução manual via Admin e tabela de histórico (`ConsistencyCheckRun`) são evolução futura.

## Proteção contra erro humano em ações sensíveis (ADR-044)

Ações administrativas perigosas têm uma camada de proteção contra **operação errada** — o backend
é a fonte final (o modal do Admin é só UX; não há bypass via API). Resumo operacional:

| Ação | Exigência |
|---|---|
| **Ajuste manual de estoque** | Motivo obrigatório; nunca deixa estoque negativo; **saída ≥50% do físico ou que zera** exige confirmação reforçada (`confirmLargeDecrease`); `expectedCurrentStock` rejeita ajuste sobre saldo defasado; concorrência protegida por `xmin` (→ "atualize a página e tente novamente"); `Idempotency-Key` evita duplo efeito |
| **Cancelar pedido (admin)** | Motivo obrigatório + **digitar o número do pedido**; pedido enviado/entregue não cancela; pagamento aprovado é estornado automaticamente |
| **Estornar** | Motivo obrigatório + **digitar o número do pedido**; já estornado / estorno pendente são bloqueados com mensagem clara |
| **Resolver/ignorar alerta crítico** | **Nota obrigatória**; a ação só marca o alerta — **não** corrige o pedido/pagamento |
| **Preço / cupom** | Preço (e promocional) **> 0**; cupom percentual **1–100** |

Todas as ações críticas continuam gerando `AdminAuditLog` e permanecem idempotentes (máquina de
estados em cancelar/estornar; `Idempotency-Key`/dedup no ajuste). Mensagens de erro trazem um `code`
estável (ver `api.md`) para a UI reagir (ex.: pedir confirmação) sem depender do texto. **Fora da v1**
(arquitetura preparada): maker-checker / aprovação em duas pessoas, 2FA em ação crítica, permissão
granular por ação. Ver ADR-044 em `decisions.md`.

## Solicitações LGPD (ADR-045)

O cliente solicita a exclusão da conta em **Privacidade e dados**; a operação revê na tela **Privacidade /
LGPD** do Admin (`ViewDataPrivacy`; aprovar/rejeitar só Administrator — `ManageDataPrivacy`).

- **Aprovar** → anonimiza o cliente (mascarra PII, revoga marketing, invalida senha/tokens, remove
  endereços/carrinho/wishlist) e conclui a solicitação. Pedidos, pagamentos, snapshots e auditoria são
  **preservados**; o cliente não loga mais.
- **Rejeitar** → exige **motivo** e libera a marca de exclusão (cliente segue ativo).
- Toda ação gera `AdminAuditLog` (`DataPrivacyRequestApproved`/`Rejected`, `CustomerAnonymized`).
- Cliente anonimizado aparece com badge **"Cliente anonimizado"** e nunca recebe recuperação de carrinho
  ou marketing. Ver `privacy.md`.

## Feature Flags / Kill Switch (ADR-046)

Na tela **Controles Operacionais** (Admin), o operador liga/desliga comportamentos sem deploy. Use para
reagir a incidentes:

- **Gateway de pagamento instável** → desligue `Payments.FastCheckoutEnabled` (ou `Payments.Enabled`): o
  checkout para de iniciar pagamentos (409 amigável) e a Store esconde o botão. Religue ao normalizar.
- **Provider de frete fora do ar** → desligue `Shipping.QuoteProviderEnabled`: usa frete estimado (se
  `Shipping.FallbackEstimatedQuoteEnabled` ligado) ou bloqueia a cotação com mensagem clara.
- **Logística indisponível** → desligue `Shipping.AutomaticShipmentCreationEnabled`: pedidos pagos NÃO
  tentam criar envio (abrem issue informativa "aguarda ação manual") e o Worker de retry não insiste.

**Kill switch ≠ erro técnico:** desligar de propósito não gera retry/spam; flag crítica desligada cria um
`OperationalAlert` (`FeatureFlagDisabled:{key}`) que **auto-resolve** ao religar. Toda alteração exige
motivo (críticas) e é auditada (`FeatureFlagChanged`). Propagação entre API e Worker em ≤30s (cache TTL).
O **webhook de pagamento não tem kill switch** na v1 (risco financeiro). Ver `feature-flags.md`.

## Diagnóstico por logs estruturados (ADR-049)

Logs JSONL com `correlationId` cruzam pedido/pagamento/webhook/frete/estoque/jobs.
Arquivos: `logs/backend-*.jsonl` (API) e `logs/worker-*.jsonl` (Worker), rotação diária.
Para investigar: o cliente/admin informa o **Código de suporte** (correlationId, também no
`ProblemDetails`) e a operação roda `grep '<correlationId>' logs/*.jsonl` (ou `jq` por
`OrderId`/`PaymentId`/`EventName`). Cada job loga `job.started/completed/failed` com `durationMs`.
Log **não substitui** auditoria (`AdminAuditLog`) nem alerta (`OperationalAlert`), mas
compartilham o `correlationId`. Guia completo em `observability.md`.
