# Pagamento (cobrança, estorno, idempotência e reconciliação)

> **Kill switch (ADR-046):** `Payments.Enabled`/`Payments.FastCheckoutEnabled` pausam a etapa de pagamento
> em runtime — `CreatePaymentCommand` recusa com **409 `feature_disabled`** e a Store esconde o botão de
> confirmar (não é erro técnico). O **webhook de pagamento NÃO tem kill switch** na v1 (risco de divergência
> financeira); segue só em `Resilience.PaymentWebhookEnabled`. Ver `feature-flags.md`.

## Cobrança

O fluxo de cartão passa pelo vault (`IPaymentMethodVault`, hoje `FakeAliasVault`) —
PAN/CVV nunca chegam ao domínio. A cobrança é executada sob a pipeline de
resiliência `payment` (ADR-039):

- **Timeout** (`ExternalIntegrations:Payment:TimeoutSeconds`).
- **Retry só com idempotency key** (`payment:{paymentId}`) — `RequireIdempotencyKey=true`.
- **Sem circuit breaker** e **sem fallback** (nunca simular aprovação).

### Timeout/incerteza ≠ falha (reconciliação)

Se a cobrança ficar **incerta** (timeout/erro transitório após o retry), o pagamento
**não** é aprovado nem recusado: permanece `Pending`, é marcado
`RequiresReconciliation` e abre-se a issue `PaymentReconciliationRequired`. O job
`reconcile-pending-payments` (Worker) consulta o provider depois
(`IPaymentGateway.GetPaymentStatusAsync`) e:

- `Approved` → aprova pelo fluxo normal (consome reserva, paga, cria frete) — **sem recobrar**;
- `Refused` → recusa;
- `Pending`/`Unknown` → tenta de novo; esgotadas as tentativas, revisão manual.

Isso evita **cobrança dupla** e **aprovação/recusa falsa**. Recusa **definitiva** do
provider (dado, não exceção) recusa o pagamento normalmente.

## Estorno (refund)

Estorno em duas fases (ADR-034): `BeginRefund` → `ConfirmRefund`/`FailRefund`. Sob a
pipeline `refund` com idempotency key (`payment:{paymentId}:refund`):

- **timeout/transitório** → mantém `RefundPending` (não marca falha) para o Worker
  (`retry-failed-refunds`) reconciliar/re-tentar — sem estorno duplo;
- **recusa definitiva** → `RefundFailed` (re-tentável/revisão);
- **sucesso** → `Refunded`.

## Webhook / idempotência de eventos

Eventos externos de pagamento são idempotentes via `ProcessedExternalEvent` +
`IdempotencyGuard` (ADR-036). O webhook fica atrás de feature flag
(`Resilience:PaymentWebhookEnabled`).

## Configuração

```json
"ExternalIntegrations": {
  "Payment": { "TimeoutSeconds": 10, "RetryCount": 1, "BackoffBaseMs": 500, "RequireIdempotencyKey": true },
  "Refund":  { "TimeoutSeconds": 10, "RetryCount": 3, "BackoffBaseMs": 500 }
}
```

Fakes para teste: `PaymentGateway:Mode=Transient` (cobrança incerta → reconciliação),
`PaymentGateway:RefundMode=Transient` (estorno pendente), `PaymentGateway:ReconcileStatus`
(desfecho da consulta de reconciliação).

## Idempotência (ADR-040)

`POST /api/payments` aceita o header `Idempotency-Key` (replay → mesmo `PaymentId`;
payload diferente com a mesma key → 409). Independente do header, há **dedup de
"pagamento ativo por pedido"**: repetir o create para um pedido que já tem pagamento
ativo (status ≠ Refused/Canceled) **retorna o pagamento existente** — nunca cria um
segundo. O índice único parcial `UX_Payments_OrderId_Active` é a última linha sob
concorrência; nova tentativa só é permitida após o pagamento anterior virar
Refused/Canceled. Concurrency token `xmin` protege aprovação/estorno concorrentes.
A cobrança no provider usa idempotency key `payment:{paymentId}` (ADR-039) — retry
não recobra. Webhook continua idempotente por `(Provider, EventId)` (ADR-036).

## Reconciliação Financeira / Fechamento (ADR-042)

> **Duas "reconciliações" distintas — não confundir:**
> - **Reconciliação de cobrança incerta** (ADR-039, acima): por **pagamento**, resolve um
>   timeout/transitório consultando o provider (`reconcile-pending-payments`).
> - **Reconciliação Financeira / Fechamento** (ADR-042): por **período**, compara o que a
>   loja registrou com o **extrato do gateway** (settlement) e classifica divergências.

A Reconciliação Financeira (área Admin **Financeiro → Reconciliação**, `api/admin/financial-reconciliation`)
gera execuções (`FinancialReconciliationRun`) que comparam a **fonte interna** (pagamentos do
período) com a **externa** (`IPaymentReconciliationProvider`). Conceitos financeiros que **não
existem** no `Payment` e passam a viver na reconciliação: **taxa**, **líquido**, **estorno como
montante**, **chargeback**, **liquidação**.

- **Taxa não é erro:** `Líquido = Bruto − Taxa`. `GrossDifference = InternalGross − ProviderGross`;
  `NetDifference = InternalGross − ProviderFees − ProviderNet` (zero quando casa, mesmo com taxa).
  Tolerância de centavos configurável.
- **Divergências** (`FinancialDivergenceType`): valor, status, faltante no gateway/interno, taxa,
  estorno, chargeback, pendência, duplicidade, aprovação tardia.
- **Casamento:** por `ExternalPaymentId`; na ausência (caminho do vault hoje grava `null`),
  por referência de pedido (`OrderNumber`).
- **Provider:** abstrato (`IPaymentReconciliationProvider` + `ExternalPaymentReconciliationRecord`);
  v1 = `FakePaymentReconciliationProvider` (deriva o extrato dos pagamentos internos + cenários
  de teste). **Mercado Pago real fica para evolução** — o motor não muda ao plugá-lo.
- **Sinais:** divergência crítica → `OperationalAlert`; divergência com impacto no pedido →
  `OrderOperationalIssue`. Ver ADR-042 em `decisions.md` e `operations.md`.

## Saneamento diário (ADR-043)

O `DailyConsistencyCheckJob` (ver `operations.md`) reusa o estorno resiliente
(`RetryFailedRefundsAsync`) e a reconciliação de cobrança (`ReconcilePendingPaymentsAsync`)
como catch-all idempotente, e **escala** (issue + alerta, sem corrigir) os casos sensíveis:
pedido cancelado/expirado com pagamento aprovado, pagamento aprovado duplicado,
`RefundPending`/`RefundFailed` antigos. **Nunca** marca pagamento como aprovado/estornado
sem confirmação externa.
