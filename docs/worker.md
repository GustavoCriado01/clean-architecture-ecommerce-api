# Worker (Hangfire) — jobs recorrentes e idempotência

O `Store.Worker` executa jobs recorrentes via Hangfire (storage PostgreSQL, schema
`hangfire`). Cada job é **idempotente** e protegido contra execução concorrente.

> **Feature flags (ADR-046):** o retry de criação de frete respeita
> `Shipping.AutomaticShipmentCreationEnabled` — desligado, o Worker **não insiste** (skip operacional,
> não erro técnico). As flags `Jobs.*` estão **preparadas** (seedadas + no Admin), mas na v1 os jobs ainda
> lêem o `Enabled` de `appsettings`. Cache de flags por processo (TTL 30s). Ver `feature-flags.md`.

## Jobs recorrentes

| Job | Cron | Função |
|---|---|---|
| `expire-awaiting-payment` | `*/N min` | Expira pedidos `AwaitingPayment` fora do prazo e libera reservas (ADR-034). |
| `retry-shipment-creation` | `*/5 min` | Reprocessa fretes `PendingCreation`/`CreationFailed` (ADR-035). |
| `retry-failed-refunds` | `*/10 min` | Re-tenta estornos pendentes/falhos de issues abertas (ADR-034). |
| `reconcile-pending-payments` | `*/5 min` | Reconcilia cobranças incertas consultando o provider (ADR-039). |
| `cleanup-idempotency-records` | `15 * * * *` | Remove `IdempotencyRecord` expirados (ADR-040) — nunca os `InProgress`. |
| `detect-stuck-orders` | `0 * * * *` | Abre issue para pedidos presos além do SLA (ADR-034). |
| `inventory-reservation-cleanup` | — | Expira reservas vencidas. |
| `abandoned-cart-recovery` | `*/30 min` | Recuperação de carrinho abandonado (ADR-032). |
| `low-stock` / `commercial-summary` | diário | Relatórios administrativos. |
| `detect-operational-alerts` | `*/15 min` | Detecta condições e popula a Central de Alertas; espelha issues abertas (ADR-041). |
| `financial-reconciliation-daily` | `0 4 * * *` | Fechamento financeiro do dia anterior (ADR-042). **Desabilitado por padrão** (`FinancialReconciliation:DailyJob:Enabled`); idempotente por período/provider. |
| `daily-consistency-check` | `0 3 * * *` | Saneamento diário (ADR-043): catch-all idempotente + detecta/escala inconsistências. `ConsistencyCheck:Enabled` (default on), `DryRun`, `MaxAutoFixPerRun`; auto-corrige só o seguro, resto vira issue/alerta. |

Além dos jobs, o Worker registra um **`JobFailureAlertFilter`** (Hangfire `IServerFilter`
global): ao falhar a execução de um job, levanta um alerta `JobRepeatedFailure` (best-effort,
via `IServiceScopeFactory`) — sem tabela de histórico de jobs nesta versão (ADR-041).

## Idempotência e concorrência (ADR-040)

- **`[DisableConcurrentExecution]`** nos jobs sensíveis (retry de frete/estorno,
  reconciliação, limpeza de idempotência): duas execuções não rodam em paralelo,
  evitando efeito duplicado.
- **Guardas de domínio**: cada job respeita a máquina de estados (status do
  pagamento/frete/reserva) e limites de tentativa — reprocessar é seguro.
- **Banco como última linha**: índices únicos (`Shipments.OrderId`,
  `UX_Payments_OrderId_Active`, `InventoryMovements.DedupKey`, `EmailLogs.DedupeKey`,
  `ProcessedExternalEvents (Provider,EventId)`) impedem duplicidade mesmo se duas
  execuções escaparem das guardas.
- **Estorno**: o serviço não inicia novo estorno se já `RefundPending`; timeout
  mantém pendente para a próxima rodada (sem estorno duplo).
- **Reconciliação**: consulta o provider e aprova/recusa o pagamento `Pending`
  sinalizado — **nunca recobra**.

Em testes, o `IBackgroundJobClient` é um no-op (não há servidor Hangfire); os
serviços de manutenção são testados diretamente.

## Logs estruturados do Worker (ADR-049)

O Worker grava em `logs/worker-*.jsonl` (JSONL, rotação diária). O `CorrelationJobFilter`
(filtro global do Hangfire) dá observabilidade uniforme a **todo** job: gera um `correlationId`
por execução (publicado em `ICorrelationContext` + `LogContext`), adiciona `JobName`/`JobRunId`
e emite `job.started`/`job.completed`/`job.failed` com `durationMs`. Jobs com kill switch
emitem `job.skipped_flag` quando a flag está desligada. Quando o job processa uma entidade,
inclua `orderId`/`paymentId` no log para cruzar com o Backend pelo mesmo formato. Ver
`observability.md`.
