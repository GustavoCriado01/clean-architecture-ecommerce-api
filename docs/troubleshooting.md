# Troubleshooting & Suporte

> Guia prático para diagnosticar e resolver os problemas mais comuns em operação.
> Use sempre o **Código de suporte** (correlationId) quando houver erro — ele aparece no
> `ProblemDetails` da API e nas telas de erro do Storefront/Admin. Ver `docs/observability.md`.

## Como rastrear um pedido (cliente reclamou)

1. Pegue o **Código de suporte** (correlationId) que o cliente/admin informou, ou o número do pedido.
2. Nos logs JSONL:
   ```bash
   grep '<correlationId>' logs/backend-*.jsonl logs/worker-*.jsonl
   jq -c 'select(.OrderId=="<id>")'        logs/backend-*.jsonl
   jq -c 'select(.OrderNumber=="ORD-...")' logs/backend-*.jsonl
   ```
3. No Admin: abra o pedido → veja status, pagamento, envio, issues e a timeline de status.
4. Cruze pagamento↔pedido↔envio↔job pelo mesmo `correlationId`.

## Sintomas comuns

| Sintoma | Causa provável | Ação |
|---|---|---|
| Cliente não consegue finalizar (checkout indisponível) | Kill switch `Store.CheckoutEnabled` off ou `MaintenanceMode` on | Admin → Controles Operacionais → religar |
| "Pagamento temporariamente indisponível" | `Payments.Enabled`/`FastCheckoutEnabled` off | Religar a flag (com motivo) |
| Pagamento aprovado mas pedido sem envio | `Shipping.AutomaticShipmentCreationEnabled` off, ou falha de provider | Ver issue `AutomaticShipmentDisabled`/`ShipmentCreationFailed`; job `retry-shipment-creation` reprocessa |
| Pedido preso em `AwaitingPayment` | Pagamento não aprovado no prazo | Job `expire-awaiting-payment-orders` expira; ver alerta de pedido preso |
| Frete com aviso "estimado" | Provider de cotação fora/desligado → fallback | Normal; ver `Shipping.QuoteProviderEnabled` |
| Job não está rodando | Flag `Jobs.*` off, ou job falhando | Admin → Alertas (`JobRepeatedFailure`); logs `job.skipped_flag`/`job.failed` no `worker-*.jsonl` |
| Cobrança incerta / timeout de pagamento | Provider lento → `RefundPending`/reconciliação | Não recobrar; job de reconciliação regulariza |
| E-mail não chegou | Provider Fake (dev) ou Resend mal configurado | Conferir `Email:Provider`/`Resend:ApiKey`; ver `EmailLog` |

## Onde olhar

- **Logs estruturados:** `logs/backend-*.jsonl`, `logs/worker-*.jsonl` (JSONL; `grep`/`jq`).
- **Alertas acionáveis:** Admin → Alertas Operacionais (circuito aberto, job falhando, pedido preso…).
- **Issues do pedido:** Admin → detalhe do pedido / Issues operacionais.
- **Auditoria de quem fez o quê:** `AdminAuditLog` (ações admin) — não confundir com log técnico.
- **Hangfire dashboard:** `/hangfire` (Worker) — estado dos jobs recorrentes.

## Produção — checklist rápido de configuração

- `ConnectionStrings:DefaultConnection`, `Jwt:Key` (≥32 bytes, **não** o dev default), `Cors:AllowedOrigins`.
- `PaymentGateway:Mode` (NÃO deixar `AlwaysApprove` em produção real — ver `roadmap.md` Fase A).
- `Email:Provider=Resend` + `Resend:ApiKey`; `Storage:R2:*` se usar imagens.
- `LoggingFiles:Path` em volume persistente; retenção conforme política.
- Secrets via variáveis de ambiente / Key Vault — nunca commitar.

## Limitações conhecidas (V1)

Pagamento/frete/fiscal **simulados** por padrão; webhook de pagamento desligado; export LGPD do
titular e E2E de navegador pendentes. Lista completa em `docs/KNOWN-ISSUES.md` e `docs/roadmap.md`.
