# Movimentações de Estoque (InventoryMovement)

`InventoryMovement` é o **livro-razão imutável do estoque**: cada entrada, saída,
reserva, liberação, expiração, consumo, cancelamento, reembolso e ajuste manual
gera uma linha de auditoria — **somente leitura** (nunca editada/excluída).

## Entidade

Campos principais: `Id, CreatedAt, ProductId, ProductNameSnapshot, ProductSkuSnapshot,
QuantityChange, MovementType, Reason, OrderId, OrderNumber, PaymentId, InvoiceId,
ReservationId, PerformedByUserId, PerformedByNameSnapshot, Notes` + snapshots de
saldo: `PhysicalBefore/After`, `ReservedBefore/After`, `AvailableBefore/After`
(`Available = Physical − Reserved`).

**Snapshots** de nome/SKU do produto garantem que o histórico antigo continue
compreensível mesmo se o produto mudar de nome/SKU.

## Convenção de saldos e quantidade

- `Physical` = estoque físico (`Product.Stock`); `Reserved` = reservas ativas;
  `Available = Physical − Reserved`.
- `QuantityChange`: **+** entrada, **−** saída, **0** neutro. Para reservas, o
  sinal reflete o impacto no **disponível** (reserva criada = −qtd; liberada/
  expirada = +qtd). Consumo reflete o impacto no **físico** (−qtd).
- Decisão: `ReservationConsumed` registra `QuantityChange = −qtd` e
  `PhysicalAfter = PhysicalBefore − qtd` (o consumo é a saída física). Não se
  registra `Sale` separado para o mesmo evento (evita saída dupla).

## Tipos (`MovementType`)

`InitialStock, ManualAdjustment, Sale, ReservationCreated, ReservationReleased,
ReservationExpired, ReservationConsumed, Cancellation, Refund, Return,
InventoryCorrection, ProductCreated, ProductUpdated`.

## Onde os movimentos são registrados

Tudo passa por **`IInventoryMovementService`** (ponto único de criação):

| Evento | Origem | Tipo | Qtd |
|---|---|---|---|
| Produto criado com estoque > 0 | `CreateProductCommand` | `InitialStock` | +estoque |
| Ajuste manual de estoque | `UpdateStockCommand` (Reason obrigatório) | `ManualAdjustment` | ±delta |
| Reserva criada (checkout) | `InventoryReservationService.CreateReservationsForOrder` | `ReservationCreated` | −qtd |
| Reserva consumida (pagamento aprovado) | `…ConsumeReservations` | `ReservationConsumed` | −qtd (físico) |
| Reserva liberada (pagamento recusado/cancelado) | `…ReleaseReservations` | `ReservationReleased` | +qtd |
| Reserva expirada (job Hangfire) | `…ExpireReservations` | `ReservationExpired` | +qtd |
| Cancelamento antes do envio | `OrderCancellationService` | `Cancellation` | +qtd |
| Reembolso antes do envio | `OrderCancellationService` (isRefund) | `Refund` | +qtd |

> Pedido **enviado/entregue** não devolve estoque automaticamente (logística
> reversa fica fora do escopo) — nenhum movimento de devolução é gerado.

## Endpoints (AdminOnly)

- `GET /api/inventory-movements` — livro-razão global, paginado. Filtros:
  `productId, sku, search, movementType, dateFrom, dateTo, orderNumber, performedByUserId, page, pageSize`.
- `GET /api/products/{productId}/inventory-movements` — histórico de um produto.
  Filtros: `movementType, dateFrom, dateTo, page, pageSize`.

## Frontend (Admin)

- **Movimentações de Estoque** (`/inventory-movements`): tabela com data, produto,
  SKU, movimento (verde/vermelho/cinza), tipo (badge), saldo físico/reservado/
  disponível, pedido, usuário, motivo. Filtros: busca produto/SKU, tipo, período,
  nº do pedido. Empty state.
- **Detalhe do produto → Histórico de Estoque**: apenas os movimentos do produto
  (colunas reduzidas).
- **Ajuste manual de estoque**: campo **Motivo obrigatório** (não salva sem motivo).

## Imutabilidade

Não há endpoints de update/delete; o repositório expõe apenas `Add` e leitura.
O histórico é auditoria pura.

## Concorrência / limitação conhecida

Os snapshots `Reserved/Available` são calculados a partir do estado pré-commit.
Em operações em lote que afetam **múltiplas reservas do mesmo produto** numa única
transação (ex.: job de expiração processando o mesmo produto repetido), os
snapshots intermediários de "reservado" podem não encadear perfeitamente — o saldo
**físico** e o `QuantityChange` permanecem sempre corretos. Documentado como
limitação da 1ª versão.

## Integração com Dashboard (futuro)

Os tipos de movimento já permitem cards futuros (entradas/saídas/expirações/ajustes
do dia) sem mudança de modelo. Não implementado nesta versão.
