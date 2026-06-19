# Frete (cálculo, envio e resiliência)

> **Kill switches (ADR-046):** `Shipping.QuoteProviderEnabled` (desligado, não chama o provider — usa frete
> estimado se `Shipping.FallbackEstimatedQuoteEnabled` ligado, senão bloqueia a cotação) e
> `Shipping.AutomaticShipmentCreationEnabled` (desligado, pedido pago **não** cria envio — abre issue
> informativa "aguarda ação manual" e o Worker de retry não insiste). Ver `feature-flags.md`.

## Cálculo de frete (cotação)

`IShippingService.CalculateAsync` calcula o custo do frete no checkout. Hoje há a
implementação `ConfigurableShippingService` (fórmula por item, seção `Shipping`),
pronta para ser trocada por um provider real (Correios/Melhor Envio) sem mexer no
domínio. O resultado (`ShippingCalculation`) carrega custo, prazo estimado e a
**origem** (`ShippingQuoteSource`: `ProviderQuote` | `Estimated`) + mensagem.

### Resiliência (ADR-039)

O cálculo é decorado por `ResilientShippingService`, que aplica a pipeline
`shipping-quote`:

- **Timeout total de 3s** (configurável em `ExternalIntegrations:ShippingQuote:TimeoutSeconds`).
- **≤1 retry** curto (backoff) — o cliente está esperando.
- **Circuit breaker** simples (abre após falhas seguidas).

Em falha/timeout/circuito aberto:

- Se `Fallback.Enabled` → retorna **valor estimado** (`EstimatedShippingCostInCents`,
  `EstimatedDeliveryDays`, `ServiceName`, `Message`) marcado como
  `ShippingQuoteSource.Estimated`. A Store mostra o selo "estimado" + mensagem; o
  pedido grava `ShippingSnapshot.Source=Estimated` + `Message`.
- Se desabilitado → propaga erro; a Store mostra erro amigável + "tentar novamente".

> Cancelamento real do cliente (token) **não** vira fallback.

Configuração (`appsettings.json`):

```json
"ExternalIntegrations": {
  "ShippingQuote": {
    "TimeoutSeconds": 3, "RetryCount": 1, "BackoffBaseMs": 200,
    "CircuitBreaker": { "Enabled": true },
    "Fallback": {
      "Enabled": true, "EstimatedShippingCostInCents": 1990,
      "EstimatedDeliveryDays": 7, "ServiceName": "Frete estimado",
      "Message": "Valor estimado. O prazo poderá ser confirmado após o processamento."
    }
  }
}
```

## Criação de envio (pós-pagamento)

`IShippingProvider.CreateShipmentAsync` cria o envio real após o pagamento aprovado
(ADR-035). `ShipmentService` aplica a pipeline `shipment-creation` (timeout + retry
com backoff + circuit breaker) com **idempotency key estável** (orderId). 

**Não há fallback falso**: se a criação falhar, o pedido permanece pago, abre-se/atualiza-se
um `OrderOperationalIssue` (`ShipmentCreationFailedAfterPayment`) e o Worker
(`retry-shipment-creation`) reprocessa; esgotadas as tentativas, vai para revisão
manual. Config em `ExternalIntegrations:ShipmentCreation`.

## Snapshot histórico

`ShippingSnapshot` (no pedido) congela custo, prazo, CEP, serviço, **origem** e
mensagem do frete no momento da compra (ADR-037/039). Pedidos antigos preservam
se o frete foi cotado ou estimado.

## Saneamento diário (ADR-043)

O `DailyConsistencyCheckJob` reusa `RetryShipmentCreationsAsync` (idempotente, respeita
`ShipmentCreationMaxRetries`) como catch-all e escala fretes esgotados para issue/alerta —
**nunca** marca um frete como criado se o provider não confirmou. Ver `operations.md`.
