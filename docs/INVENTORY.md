# Estoque: físico, reservado e disponível (InventoryReservation)

Este módulo resolve o problema clássico do "último item": dois clientes tentando
comprar a última unidade ao mesmo tempo. A solução separa três conceitos:

- **Estoque físico** — `Product.Stock`. Unidades que existem de fato no depósito.
- **Estoque reservado** — soma das `InventoryReservation` com status `Active`.
- **Estoque disponível** — `AvailableStock = Stock − reservas ativas`. É o que o
  storefront mostra e valida.

> Não persistimos `AvailableStock`: ele é sempre calculado, evitando divergência.

## Entidade `InventoryReservation`

| Campo | Descrição |
|---|---|
| Id, ProductId, OrderId, CustomerId, Quantity | Identidade e vínculo |
| Status | `Active` / `Consumed` / `Released` / `Expired` |
| ExpiresAt, CreatedAt, ConsumedAt?, ReleasedAt? | Datas do ciclo de vida |

Estados:

- **Active** — segura disponibilidade (não mexe no físico).
- **Consumed** — pagamento aprovado: o físico foi decrementado.
- **Released** — pagamento recusado/cancelado antes do consumo: devolve disponibilidade.
- **Expired** — prazo vencido sem pagamento: devolve disponibilidade.

Índices: `(ProductId, Status)`, `(OrderId)`, `(Status, ExpiresAt)`.

## Quando a reserva é criada

No **fechamento do pedido** (`CreateOrderFromCartCommand`). Para cada item:

1. `SELECT ... FOR UPDATE` nas linhas dos produtos (lock pessimista).
2. `disponível = Stock − reservas ativas`. Se `disponível < quantidade` →
   `InsufficientStockException` com a mensagem **"Produto sem estoque disponível no momento."**
3. Cria `InventoryReservation` `Active` com `ExpiresAt = now + InventoryReservation:ExpirationMinutes` (default **15**).

Tudo dentro de uma transação (`IUnitOfWork.ExecuteInTransactionAsync`) — o lock +
inserts são atômicos.

## Quando é consumida (pagamento aprovado)

`SimulatePaymentApprovalCommand` → `ConsumeReservationsAsync`:

1. Para cada item do pedido, `Product.DecreaseStock(qty)` (barra estoque negativo).
2. Marca a reserva como `Consumed` (ou cria uma `Consumed` para auditoria se a
   original já havia expirado — sem oversell graças ao `DecreaseStock`).
3. `Order = Paid`. Tudo na mesma `UnitOfWork`.

## Quando é liberada

- **Pagamento recusado** (`SimulatePaymentRefusalCommand`) → `ReleaseReservationsAsync`.
- **Cancelamento/Reembolso antes do envio** → libera ativas e **devolve o físico**
  das reservas já consumidas (`RestockConsumedAsync`).

## Quando expira (Hangfire)

`InventoryReservationCleanupJob` roda **a cada 1 minuto** no Worker e chama
`ExpireReservationsAsync`: reservas `Active` com `ExpiresAt < now` viram `Expired`
(devolve disponibilidade). Não envia e-mails nesta versão. O pedido não é alterado;
se um pagamento chegar depois, o consumo revalida o físico (sem oversell).

## Cancelamento / Reembolso

| Situação | Estoque |
|---|---|
| Reservas ainda `Active` | Liberadas (devolve disponível) |
| Reservas `Consumed`, pedido **antes** de `Shipped` | Físico devolvido |
| Pedido `Shipped`/`Delivered` | Não devolve (não é cancelável; devolução física é fluxo futuro) |

A decisão é **automática** pelo estado das reservas + status do pedido — o antigo
flag `RestockItems` virou legado/ignorado.

## Concorrência

Lock pessimista `SELECT ... FOR UPDATE` nas linhas de `Products` serializa a criação
de reservas concorrentes do mesmo produto. Resultado no "último item":

- apenas um pedido é criado;
- o outro recebe erro amigável (`400/409`);
- estoque nunca fica negativo; reservas nunca ultrapassam o físico.

## Nota Fiscal

Status de NF **não** consome estoque — a reserva já foi consumida no pagamento.
Fluxo: Pedido criado → reserva `Active` → pagamento aprovado → reserva `Consumed` →
Pago → Preparando → Aguardando NF → NF emitida → Enviado → Entregue.

## API / DTOs

`ProductDto` e `ProductSummaryDto` expõem:

```json
{ "stock": 10, "reservedStock": 3, "availableStock": 7 }
```

Admin vê os três; o storefront usa `availableStock`.

## Configuração

```
InventoryReservation__ExpirationMinutes=15
```

## Riscos remanescentes

- Devolução **física** de itens já enviados (logística reversa) está fora do escopo.
- O job de limpeza não cancela o pedido nem envia e-mail (decisão da 1ª versão).
- O lock pessimista usa a estratégia padrão do Postgres; sob altíssima contenção,
  considerar fila/serialização adicional.
