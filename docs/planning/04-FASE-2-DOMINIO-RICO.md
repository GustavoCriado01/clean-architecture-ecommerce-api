# Fase 2 — Domínio Rico

## Objetivo

Criar o núcleo de negócio da loja virtual.

A camada Domain deve ser independente de tecnologia.

Não usar Entity Framework, ASP.NET, Azure, HTTP ou banco de dados nesta camada.

## Tarefas

- [x] Criar classe base Entity
- [x] Criar classe base AggregateRoot
- [x] Criar interface/domain event base, se necessário
- [x] Criar exceptions de domínio
- [x] Criar Value Object `Money`
- [x] Criar Value Object `Email`
- [x] Criar Value Object `Address`
- [x] Criar Value Object `Sku`
- [x] Criar entidade/agregado `Product`
- [x] Criar entidade/agregado `Category`
- [x] Criar entidade/agregado `Customer`
- [x] Criar entidade/agregado `Cart`
- [x] Criar entidade/agregado `Order`
- [x] Criar entidade `Payment`
- [x] Criar entidade/agregado `Coupon`

## Regras de Produto

- [x] Produto deve ter nome válido.
- [x] SKU deve existir.
- [~] SKU deve ser único na persistência. (Domain valida formato/presença; unicidade é constraint da Infrastructure — Fase 4)
- [x] Preço não pode ser negativo.
- [x] Preço promocional não pode ser maior que preço original.
- [x] Estoque não pode ser negativo.
- [x] Produto inativo não pode ser vendido.
- [x] Produto sem estoque não pode ser vendido.
- [x] Deve ser possível ativar/inativar produto.
- [x] Deve ser possível aumentar/reduzir estoque com validação.

## Regras de Categoria

- [x] Categoria deve ter nome.
- [x] Categoria deve ter slug.
- [~] Slug deve ser único na persistência. (constraint da Infrastructure — Fase 4)
- [x] Categoria pode ser ativa/inativa.
- [ ] Categoria inativa não deve aceitar novos produtos, se a regra for aplicada. (não aplicada nesta fase — regra a definir na Application/Fase 3)

## Regras de Cliente

- [x] Cliente deve ter nome.
- [x] Cliente deve ter e-mail válido.
- [~] E-mail deve ser único na persistência. (constraint da Infrastructure — Fase 4)
- [x] Cliente pode ter múltiplos endereços.
- [x] Um endereço pode ser principal.
- [x] Não deve haver dois endereços principais simultaneamente.

## Regras de Carrinho

- [x] Carrinho deve aceitar itens.
- [x] Item deve ter quantidade maior que zero.
- [x] Produto inativo não pode ser adicionado.
- [x] Quantidade não pode exceder estoque disponível.
- [x] Total deve ser calculado a partir dos itens.
- [x] Alterar quantidade recalcula total.
- [x] Remover item recalcula total.
- [x] Carrinho pode ser limpo.

## Regras de Pedido

- [x] Pedido deve ter pelo menos um item.
- [x] Pedido deve ter cliente.
- [x] Pedido deve ter endereço de entrega.
- [x] Pedido não pode ser criado com produto inativo.
- [x] Pedido não pode ser criado sem estoque suficiente.
- [x] Total = subtotal + frete - desconto.
- [x] Total não pode ser negativo.
- [~] Número do pedido deve ser único na persistência. (Domain só valida presença; unicidade é constraint da Infrastructure — Fase 4)
- [x] Status deve seguir fluxo válido.
- [x] Pedido cancelado não pode ser enviado.
- [x] Pedido entregue não pode ser cancelado diretamente.
- [x] Pedido pago não pode voltar para criado.

## Status de Pedido

Sugestão:

```text
Created
AwaitingPayment
Paid
Preparing
Shipped
Delivered
Canceled
Refunded
```

## Regras de Pagamento

- [x] Pagamento deve ter pedido.
- [x] Pagamento deve ter valor.
- [x] Valor não pode ser negativo. (mais estrito: valor deve ser maior que zero)
- [x] Status deve seguir fluxo válido.
- [x] Pagamento aprovado deve permitir atualização do pedido. (`PaymentApprovedDomainEvent` permitirá orquestração na Application — Fase 3)
- [x] Pagamento recusado deve ser registrado. (`RefusalReason` armazenado)

## Status de Pagamento

Sugestão:

```text
Pending
Approved
Refused
Canceled
Refunded
```

## Regras de Cupom

- [x] Cupom deve ter código.
- [x] Cupom pode ser percentual ou valor fixo.
- [x] Percentual não pode ser maior que 100%.
- [x] Cupom expirado não pode ser usado.
- [x] Cupom inativo não pode ser usado.
- [x] Cupom com uso máximo atingido não pode ser usado.
- [x] Cupom pode exigir valor mínimo de pedido.
- [x] Desconto não pode deixar pedido negativo. (capado em `Coupon.CalculateDiscount` e clamp final em `Order.Create`)

## Domain Events sugeridos

- [x] ProductCreatedDomainEvent
- [x] ProductStockChangedDomainEvent
- [x] OrderCreatedDomainEvent
- [x] OrderPaidDomainEvent
- [x] OrderCanceledDomainEvent
- [x] PaymentApprovedDomainEvent

## Critérios de aceite

- [x] Domain não referencia Infrastructure.
- [x] Domain não referencia Api.
- [x] Domain não referencia Entity Framework.
- [x] Regras principais estão dentro das entidades/value objects.
- [x] Entidades não são anêmicas.
- [x] Invariantes são protegidas.
- [x] Testes unitários básicos do domínio passam. (141/141)

## Prompt para o Claude Code

```text
Implemente a Fase 2 de domínio rico.

Não use Entity Framework nesta fase.
Não crie controllers.
Não implemente banco de dados ainda.

Crie entidades ricas, value objects, enums, exceptions e testes unitários iniciais para as principais regras de negócio.
Ao final, rode dotnet build e dotnet test.
Atualize os checklists e o arquivo 99-PROGRESSO.md.
```
