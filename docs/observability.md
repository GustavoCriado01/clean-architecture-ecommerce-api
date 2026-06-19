# Observabilidade — Logs Estruturados com Correlação Cruzada (ADR-049)

> Logs estruturados (JSONL) com `correlationId` atravessando request HTTP → handler →
> serviços → providers → Worker/jobs. Objetivo: abrir um pedido e **encontrar nos logs
> tudo** que aconteceu (criação, pagamento, webhook, estoque, frete, alertas, jobs, erros).

## Por que logs estruturados (e JSONL em arquivo na V1)

Texto livre não é pesquisável de forma confiável. Com **JSON por linha** (JSONL), cada
campo (`OrderId`, `PaymentId`, `CorrelationId`, `EventName`…) é uma propriedade — dá para
filtrar/cruzar com `grep`/`jq` hoje e migrar para ELK/Loki/Datadog/App Insights/OpenTelemetry
depois sem reescrever a aplicação. Na V1 gravamos em **arquivo local** (simples, sem
infra externa); a arquitetura já está pronta para evoluir o sink.

## Stack

- **Serilog** (já no projeto) + `Serilog.Sinks.File` + `Serilog.Formatting.Compact`
  (`CompactJsonFormatter`). Console permanece (legível em Dev); o arquivo é o JSONL.
- Configuração compartilhada em `Store.Infrastructure/Observability/SerilogConfigurationExtensions.cs`
  (`AddStructuredFileLogging`), usada por API e Worker.

## Formato e arquivos

- **CompactJsonFormatter**: campos padrão do Serilog usam o prefixo `@` —
  `@t` (timestamp), `@l` (level; ausente = Information), `@mt`/`@m` (message), `@x` (exception),
  `@tr`/`@sp` (trace/span). As demais chaves são as propriedades estruturadas (ex.: `OrderId`).
- **Um arquivo por processo**, rotação diária:
  - API/Backend → `logs/backend-YYYYMMDD.jsonl`
  - Worker → `logs/worker-YYYYMMDD.jsonl`
- Rotação diária + `RetainedFileCountLimit=14` + teto `FileSizeLimitBytes=100MB` (rola ao atingir).
- Caminho/ativação por `appsettings` (seção `LoggingFiles`); em produção aponte para volume persistente.
- **`logs/` está no `.gitignore`** (não versionar logs).

```json
"LoggingFiles": {
  "Enabled": true,
  "Path": "logs/backend-.jsonl",
  "RollingInterval": "Day",
  "RetainedFileCountLimit": 14,
  "FileSizeLimitBytes": 104857600,
  "MinimumLevel": "Information"
}
```

## Exemplo de log

```json
{"@t":"2026-06-20T10:15:30.12Z","@mt":"{EventName} {Message}","EventName":"checkout.order_created",
 "Message":"Pedido criado a partir do carrinho.","OrderId":"1300f306-…","OrderNumber":"ORD-2026…",
 "CartId":"51d3…","CustomerId":"af59…","IdempotencyKey":"checkout:51d3…","TotalAmount":120.0,
 "CorrelationId":"1aae313e4b504bd2a91a4661c5450f1b","TraceId":"00-93a2…","Application":"Backend"}
```

## CorrelationId end-to-end

- **Middleware** `CorrelationIdMiddleware` (API): reutiliza um `X-Correlation-Id` **válido**
  (alfanumérico/`._:-`, ≤128 chars) recebido; senão gera (`Guid N`). Sempre **devolve** o
  header na resposta. Publica em `LogContext` (CorrelationId/RequestId/TraceId), em
  `HttpContext.Items` (para o ProblemDetails) e em `ICorrelationContext`.
- **`ICorrelationContext`** (`AsyncLocal`): qualquer handler/serviço lê o correlationId atual —
  serve tanto a HTTP quanto a jobs.
- **Worker**: `CorrelationJobFilter` (filtro global do Hangfire) gera um `correlationId` por
  execução, publica `JobName`/`JobRunId` e loga `job.started`/`job.completed`/`job.failed`
  (com `durationMs`). Vale para **todos** os jobs.
- **ProblemDetails**: inclui `correlationId` (além de `traceId`). O frontend expõe como
  **"Código de suporte"** (Store e Admin) — sem stack trace, sem exception interna.

## Campos padrão

Nomes canônicos em `Store.Application/Observability/LogFields.cs`. Principais:
`EventName, CorrelationId, RequestId, TraceId, UserId, AdminUserId, CustomerId, CartId, OrderId,
OrderNumber, PaymentId, ExternalPaymentId, ProviderEventId, ProcessedExternalEventId, ShipmentId,
TrackingNumber, ProductId, Sku, InventoryReservationId, OperationalIssueId, OperationalAlertId,
ProviderName, IdempotencyKey, JobName, JobRunId, Attempt, DurationMs, Status, ErrorCode,
ExceptionType, SanitizedErrorMessage`. Use sempre como **propriedade** (helper `ILogger.LogEvent`),
nunca concatenado na mensagem.

## Event names

Em `Store.Application/Observability/LogEvents.cs`. Instrumentados na **1ª leva**:
`checkout.started/cart_validated/stock_reserved/order_created/idempotency_hit/blocked`,
`payment.created/approved/duplicate_blocked`, `webhook.received/duplicate/processed/ignored`,
`inventory.reserved/insufficient`, `shipment.created/creation_failed`, `job.started/completed/
failed/skipped_flag`. Reservados (documentados) para a **2ª leva**: `email.*`, `issue.*`,
`alert.*`, `featureflag.*`, `lgpd.*`.

## Como pesquisar (suporte e diagnóstico)

Tudo de um pedido (qualquer campo serve de chave):

```bash
# por correlationId (o "código de suporte" que o cliente/admin informa)
grep '1aae313e4b504bd2a91a4661c5450f1b' logs/backend-*.jsonl

# por pedido (id ou número), com jq:
jq -c 'select(.OrderId=="1300f306-…")' logs/backend-*.jsonl
jq -c 'select(.OrderNumber=="ORD-2026…")' logs/backend-*.jsonl

# por pagamento / evento de provider
jq -c 'select(.PaymentId=="…")' logs/*.jsonl
jq -c 'select(.EventName=="payment.approved")' logs/backend-*.jsonl

# um job específico (Worker)
jq -c 'select(.JobName=="DetectOperationalAlertsJob.RunAsync")' logs/worker-*.jsonl
```

Fluxo de suporte: o cliente/admin informa o **Código de suporte** (correlationId) → a
operação faz `grep` desse id nos dois arquivos e vê todo o rastro (HTTP + jobs correlatos).

## Segurança / LGPD nos logs

- **Não** logar: senha, hash de senha, JWT/refresh/reset/confirmation token, Authorization
  header, API keys, secrets, número de cartão/CVV, documento/endereço completos sem necessidade,
  body de request sensível, metadata bruta de provider com PII.
- **Regra de ouro:** logar **IDs/refs**, não dados pessoais.
- **`SensitiveDataDestructuringPolicy`**: ao destruturar objetos `Store.*`, redige
  propriedades com nomes sensíveis (`password`, `*token*`, `authorization`, `cvv`, `card`…).
- **`LogSanitizer`**: `MaskEmail` (`m***@dominio.com`), `MaskDocument` (`***09`),
  `SanitizeException` (mensagem curta sem PII/stack).
- O request logging do Serilog **não** registra headers/body (Authorization não vaza).

## Log × Auditoria × Alerta (não confundir)

| Mecanismo | Para quê | Exemplo |
|---|---|---|
| **Log estruturado** (este doc) | diagnóstico técnico/operacional | provider lento, webhook duplicado, job falhou |
| **AdminAuditLog** | auditoria de ação administrativa (ADR-031/044) | admin cancelou pedido, mudou flag, exportou |
| **OperationalAlert** | problema **acionável** no Admin (ADR-041) | job falhando repetidamente, circuito aberto |

Log **não substitui** auditoria. Mas compartilham `correlationId` quando possível
(`AdminAuditLog`, `AdminAccessLog`, `OperationalAlert`, `OrderOperationalIssue`,
`ProcessedExternalEvent`, `EmailLog` já têm coluna `CorrelationId`). Todo alerta crítico tem
correlação suficiente para achar os logs.

## Escopo da V1 e evolução

**1ª leva (entregue):** infra JSONL + correlationId end-to-end + ProblemDetails/código de
suporte + eventos de checkout/pagamento/webhook/frete/estoque/jobs.

**2ª leva (planejada):** eventos de e-mail, LGPD, feature flags, issues/alerts e todos os
jobs secundários; carimbar `correlationId` em issues/alerts/e-mail criados fora do HTTP.

**Futuro (fora da V1):** App Insights / OpenTelemetry / ELK / Grafana Loki / Datadog,
tracing distribuído avançado, dashboard de logs, SIEM, alertas por query. A troca de **sink**
não exige mudar a aplicação (campos e event names já padronizados).
