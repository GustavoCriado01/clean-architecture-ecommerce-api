# Regras de Negócio — E-commerce (V1 para PME)

> Documento central e **vivo** das regras de negócio do produto. Objetivo: tornar a V1
> **vendável e previsível** — cada regra declara seu **intuito**, **status**, **onde está no
> código**, **comportamento esperado**, **mensagens** (cliente/admin), **risco se falhar**,
> **testes** e se **bloqueia a venda da V1**.
>
> Legenda de **Status**: ✅ Implementada · 🟡 Parcial · ⛔ Ausente · 🔁 Precisa Revisão.
> Referências de decisão: ver `docs/decisions.md` (ADRs). Fluxos ponta a ponta: `docs/e2e-flows.md`.
> Cobertura de testes E2E: `docs/testing/e2e-plan.md`.

## Sumário por bloqueio de venda

| # | Regra | Status | Bloqueia V1? |
|---|---|---|---|
| 1 | Não permitir estoque negativo | ✅ | — (já atendida) |
| 2 | Reserva de estoque no checkout, baixa só na aprovação | ✅ | — |
| 3 | Um pedido por checkout (idempotência) | ✅ | — |
| 4 | Pagamento atrasado não reabre pedido cancelado/expirado | ✅ | — |
| 5 | Estorno automático ao cancelar pedido pago | ✅ | — |
| 6 | Janela de cancelamento do cliente (antes do envio) | ✅ (ADR-048) | — |
| 7 | Máquina de estados do pedido endurecida | ✅ | — |
| 8 | Cupom: percentual 1–100 e desconto ≤ subtotal | ✅ | — |
| 9 | Frete com timeout + fallback estimado | ✅ | — |
| 10 | Kill switch de pagamento / checkout / carrinho / manutenção | ✅ (ADR-046/048) | — |
| 11 | Flags sem efeito não podem parecer funcionais | ✅ (ADR-048) | — |
| 12 | Confirmação reforçada em ações destrutivas do admin | ✅ (ADR-044) | — |
| 13 | LGPD: consentimento, exclusão com aprovação e anonimização | ✅ (ADR-045) | — |
| 14 | Exportação respeita RBAC e LGPD | ✅ (ADR-047) | — |
| 15 | Mensagens de erro humanas e estáveis (`code`) | 🟡 | Não (recomendado refinar) |
| 16 | Exportação LGPD do próprio titular (art. 18) | ⛔ (roadmap) | Não (documentado) |
| 17 | Webhook de pagamento de verdade (provider real) | ⛔ (roadmap) | Não (V1 usa aprovação simulada) |

---

## Bloco: Estoque

### Regra: Não permitir estoque negativo

#### Intuito
Evitar venda de produto indisponível, inconsistência operacional e erro de inventário.

#### Status
✅ Implementada

#### Aplicação
- Backend: `Product`/`Inventory` (domínio), `IInventoryReservationService`, ajuste manual com `xmin` (ADR-044). Concorrência otimista bloqueia escrita sobre dado desatualizado.
- Admin: tela de produto/estoque com ajuste protegido (estoque esperado + confirmação de baixa grande ≥50% ou zerar).
- Store: catálogo mostra disponível = físico − reservas; `QuantityStepper` limita a quantidade.
- Worker: `InventoryReservationCleanupJob` libera reservas expiradas.

#### Comportamento esperado
O estoque físico nunca fica abaixo de zero. Reservas, baixas, cancelamentos e estornos respeitam a regra; ajuste manual exige confirmação reforçada quando reduz muito.

#### Mensagem cliente
"Estoque insuficiente para este produto."

#### Mensagem admin
"Não foi possível ajustar o estoque: o ajuste deixaria o produto com estoque negativo." / "O estoque mudou desde que você abriu a tela. Recarregue e tente novamente." (`stock_conflict`)

#### Risco se falhar
Venda sem estoque, divergência operacional e prejuízo financeiro.

#### Testes existentes
Unit de domínio (reserva/baixa/insuficiência), integração de ajuste com conflito `xmin`, refund que restitui estoque.

#### Testes faltantes
E2E "duas compras concorrentes do último item".

#### Bloqueia venda da V1?
Não (já atendida).

### Regra: Reserva no checkout, baixa só na aprovação do pagamento

#### Intuito
Não derrubar o estoque físico antes de receber; evitar "buraco" entre pedido e pagamento.

#### Status
✅ Implementada

#### Aplicação
- Backend: `CreateOrderFromCartCommand` cria reservas em transação; baixa física no `PaymentApprovalService`.

#### Comportamento esperado
Criar pedido reserva; aprovar pagamento consome a reserva (baixa física); cancelar/expirar libera a reserva.

#### Mensagem cliente
"Item indisponível no momento." (quando reserva falha)

#### Mensagem admin
Reservas e movimentos visíveis em `INVENTORY-MOVEMENTS`.

#### Risco se falhar
Overselling ou estoque preso indevidamente.

#### Testes existentes
Integração de checkout + aprovação; cleanup de reservas.

#### Testes faltantes
E2E completo de expiração liberando reserva.

#### Bloqueia venda da V1?
Não.

---

## Bloco: Pedido e ciclo de vida

### Regra: Um pedido por checkout (idempotência)

#### Intuito
Duplo clique, retry de rede ou duas requisições concorrentes do mesmo carrinho **não** geram dois pedidos.

#### Status
✅ Implementada (ADR-040)

#### Aplicação
- Backend: `CreateOrderFromCartCommand` + `IIdempotencyService` (chave do header `Idempotency-Key` ou fallback `checkout:{cart}:{versão}`), unicidade `(Scope,Key)` no banco arbitra a corrida.

#### Comportamento esperado
A segunda chamada idêntica devolve o **mesmo** pedido; corrida concorrente retorna 409 `idempotency_in_progress`.

#### Mensagem cliente
Transparente (recebe o mesmo pedido). Em corrida: "Estamos processando seu pedido, aguarde um instante."

#### Mensagem admin
N/A (sem pedido duplicado).

#### Risco se falhar
Cobrança/pedido em duplicidade, atrito e estorno.

#### Testes existentes
Integração de idempotência de checkout/pagamento.

#### Testes faltantes
E2E de duplo clique no botão "Confirmar pedido".

#### Bloqueia venda da V1?
Não.

### Regra: Máquina de estados do pedido endurecida

#### Intuito
Impedir transições impossíveis (ex.: reabrir pedido enviado/cancelado) e refletir a realidade operacional.

#### Status
✅ Implementada (ADR-035)

#### Aplicação
- Backend: `Order.AllowedTransitions` + `TransitionTo`; `ChangeOrderStatusCommand` valida invariantes cruzadas (Paid/Preparing/Shipped exigem pagamento aprovado).

#### Comportamento esperado
Só transições válidas; `Shipped → Delivered` apenas; `Canceled/Refunded/Expired/Failed/Delivered` são terminais. `UpdatedAt` registra a última atividade (ADR-048).

#### Mensagem cliente
N/A (operação interna). O cliente vê o status atual.

#### Mensagem admin
"Não é possível mudar de {atual} para {novo}." (transição inválida)

#### Risco se falhar
Pedido inconsistente, expedição/financeiro errados.

#### Testes existentes
Unit de transições + resiliência (pagamento tardio não reabre); integração de bloqueio Paid/Preparing sem pagamento.

#### Testes faltantes
E2E do ciclo admin Paid→Preparing→Shipped→Delivered.

#### Bloqueia venda da V1?
Não.

### Regra: Janela de cancelamento do cliente (somente antes do envio)

#### Intuito
O cliente resolve sozinho enquanto é seguro; depois do envio, a decisão passa por suporte/devolução (logística e fiscal).

#### Status
✅ Implementada (ADR-048)

#### Aplicação
- Backend: `Order.CanBeCanceledByCustomer` (Created, AwaitingPayment, Paid, Preparing, AwaitingInvoice, InvoiceIssued) + `CancelOrderCommand` (cliente bloqueado após envio com `order_already_shipped`). Admin **não** sofre a restrição (regra própria, ADR-044).
- Store: `CANCELABLE_ORDER_STATUSES` esconde o botão "Cancelar pedido" após envio (espelha o backend).

#### Comportamento esperado
Cliente cancela só antes de `Shipped`; admin pode cancelar com confirmação reforçada + motivo.

#### Mensagem cliente
"Este pedido já foi enviado e não pode mais ser cancelado diretamente. Entre em contato com o suporte para verificar as opções disponíveis."

#### Mensagem admin
Cancelamento administrativo exige motivo + digitar o número do pedido (`confirmation_required`).

#### Risco se falhar
Cliente cancela pedido já despachado → prejuízo logístico/fiscal e disputa.

#### Testes existentes
Unit de domínio (janela + `UpdatedAt`); integração `PatchCancel_AfterShipped → 409 order_already_shipped`.

#### Testes faltantes
E2E storefront escondendo o botão após envio.

#### Bloqueia venda da V1?
Não (resolvido nesta fase).

### Regra: Estorno automático ao cancelar pedido pago

#### Intuito
Nunca deixar o estado inválido "pedido cancelado + pagamento aprovado".

#### Status
✅ Implementada

#### Aplicação
- Backend: `IOrderCancellationService.CancelWithAutoRefundAsync` (cancela + estorna na mesma transação); `RetryFailedRefundsJob` reprocessa estorno pendente.

#### Comportamento esperado
Cancelar pedido com pagamento aprovado dispara estorno (ou `RefundPending` + retry).

#### Mensagem cliente
"Pedido cancelado. Caso exista pagamento aprovado, o estorno será processado."

#### Mensagem admin
Estorno administrativo exige motivo + número do pedido (ADR-044).

#### Risco se falhar
Cliente cobrado por pedido cancelado.

#### Testes existentes
Integração de refund (restock + status Refunded); retry de estorno.

#### Testes faltantes
E2E de estorno end-to-end.

#### Bloqueia venda da V1?
Não.

### Regra: Pagamento atrasado não reabre pedido encerrado

#### Intuito
Webhook/aprovação que chega tarde não "ressuscita" pedido cancelado ou expirado.

#### Status
✅ Implementada (ADR-035/039)

#### Aplicação
- Backend: camada de resiliência usa `Order.CanTransitionTo` antes de aplicar; pagamento tardio em pedido terminal vira issue/alerta, não transição.

#### Comportamento esperado
Aprovação tardia em pedido encerrado → registrada como divergência, não reabre.

#### Risco se falhar
Expedir pedido cancelado.

#### Testes existentes
Unit de resiliência de transição.

#### Bloqueia venda da V1?
Não.

---

## Bloco: Carrinho e Cupom

### Regra: Carrinho único por cliente; checkout esvazia o carrinho

#### Status
✅ Implementada

#### Aplicação
Backend `Cart` (1 ativo/cliente); `CreateOrderFromCartCommand` chama `cart.Clear()`. Store: `cartStore` local + sync.

#### Comportamento esperado
Após finalizar, o carrinho fica vazio; recuperação de abandono marca conversão.

#### Bloqueia venda da V1?
Não.

### Regra: Cupom — percentual 1–100 e desconto nunca maior que o subtotal

#### Intuito
Evitar cupom com 0%/negativo e total de pedido negativo.

#### Status
✅ Implementada (ADR-044)

#### Aplicação
Backend `Coupon` (validação de faixa) + `CalculateDiscount` (cap no subtotal).

#### Mensagem cliente
"Cupom inválido ou expirado." / "Cupom não aplicável a este pedido."

#### Mensagem admin
"O percentual deve estar entre 1 e 100."

#### Risco se falhar
Venda com prejuízo, total negativo.

#### Testes existentes
Unit de cupom; preview de cupom no checkout.

#### Bloqueia venda da V1?
Não.

---

## Bloco: Frete

### Regra: Cotação de frete com timeout e fallback estimado

#### Intuito
Indisponibilidade do provedor de frete não pode travar a venda.

#### Status
✅ Implementada (ADR-039)

#### Aplicação
Backend `ResilientShippingService` (Polly v8, timeout 3s, fallback estimado controlado por flag). Store: checkout mostra se o frete é estimado.

#### Comportamento esperado
Provider lento/fora → frete estimado (se permitido) com aviso; se desligado e sem fallback, cotação bloqueada com mensagem.

#### Mensagem cliente
"Frete estimado — o valor final pode variar." / "Não foi possível calcular o frete agora. Tente novamente."

#### Risco se falhar
Checkout travado ou frete errado.

#### Testes existentes
Unit/integração de resiliência de frete.

#### Bloqueia venda da V1?
Não.

---

## Bloco: Pagamento

### Regra: Kill switch de pagamento (Payments.Enabled / FastCheckoutEnabled)

#### Intuito
Pausar pagamentos operacionalmente (ex.: gateway instável) sem deploy.

#### Status
✅ Implementada (ADR-046)

#### Aplicação
Backend `CreatePaymentCommand.RequireEnabledAsync`; Store oculta/bloqueia a etapa de pagamento; bloco público `operational`.

#### Mensagem cliente
"Pagamento temporariamente indisponível. Tente novamente mais tarde."

#### Mensagem admin
Flag crítica exige motivo; gera alerta operacional enquanto desligada.

#### Bloqueia venda da V1?
Não.

### Regra: Webhook de pagamento real (provider externo)

#### Intuito
Conciliar aprovação assíncrona vinda do provedor (ex.: Mercado Pago).

#### Status
⛔ Ausente na V1 (decisão de produto)

#### Aplicação
V1 usa **aprovação simulada** (`/api/payments/{id}/simulate-approval`) e reconciliação por polling. `Resilience.PaymentWebhookEnabled=false` por padrão (documentado).

#### Comportamento esperado (futuro)
Receber, validar assinatura, armazenar e reprocessar idempotentemente o evento do provedor.

#### Risco se faltar
Em produção com gateway real, a confirmação automática depende de integração futura. Para a V1 (gateway fake), não há impacto.

#### Bloqueia venda da V1?
Não — **documentado** como limitação e roadmap. Desligar webhook exige estratégia de armazenamento/reprocessamento, por isso fica fora da V1 de feature flags.

---

## Bloco: Disponibilidade da loja (Feature Flags / Kill Switch)

### Regra: Manutenção / Checkout / Carrinho desligáveis sem deploy

#### Intuito
Permitir à PME pausar compras (manutenção, problema operacional) com segurança.

#### Status
✅ Implementada (ADR-046/048)

#### Aplicação
- Backend (barreira real): `CreateOrderFromCartCommand.EnsureCheckoutAvailableAsync` (CheckoutEnabled + MaintenanceMode) e `AddItemToCartCommand` (CartEnabled + MaintenanceMode).
- Store: `MaintenanceBanner` global; `CheckoutPage`/`CartPage` bloqueiam com mensagem por motivo; `ProductDetailPage` desabilita adicionar/compra expressa.
- Admin: tela "Controles Operacionais".

#### Comportamento esperado
Manutenção LIGADA ou checkout/carrinho DESLIGADOS bloqueiam a ação no servidor **e** na UI; navegação no catálogo continua.

#### Mensagem cliente
"A loja está em manutenção no momento. Tente novamente em alguns minutos." / "O checkout está temporariamente indisponível…" / "O carrinho está temporariamente indisponível…"

#### Mensagem admin
Flag crítica exige motivo; alerta operacional enquanto em estado degradado.

#### Risco se falhar
Vender durante manutenção ou não conseguir pausar a loja.

#### Testes existentes
Integração: `PostOrder_CheckoutDisabled → 409`, `PostOrder_MaintenanceMode → 409`; unit do catálogo; testes de UI de checkout/flags.

#### Testes faltantes
E2E storefront com manutenção ligada (banner + botões).

#### Bloqueia venda da V1?
Não (resolvido nesta fase).

### Regra: Flag sem efeito não pode parecer funcional

#### Intuito
Nunca vender uma V1 com botão que aparenta desligar algo mas não faz nada.

#### Status
✅ Implementada (ADR-048)

#### Aplicação
- Backend: `FeatureFlagCatalog.NotYetEffective` + `IsImplemented`; DTO expõe `isImplemented`; `SetFeatureFlagCommand` **rejeita** alterar flag planejada (`feature_not_implemented`).
- Admin: badge "Planejada", aviso "Sem efeito nesta versão" e toggle desabilitado ("Em breve").

#### Flags marcadas como Planejada/Futuro na V1
`Payments.RefundsEnabled`, `Shipping.ShipmentCreationEnabled`, `Emails.Enabled`, `Emails.TransactionalEnabled`, `Emails.AbandonedCartEnabled`, `Emails.AutomaticSendingEnabled`.

#### Flags efetivas na V1
Pagamento (Enabled/FastCheckout), Frete (QuoteProvider/Fallback/AutomaticShipmentCreation), Loja (Checkout/Cart/Maintenance), Jobs (recuperação de carrinho, consistência diária, detecção de alertas, reconciliação financeira diária, limpeza de idempotência).

#### Mensagem admin
"Esta funcionalidade está planejada e ainda não tem efeito nesta versão."

#### Risco se falhar
Operador confia em controle que não funciona (ex.: "desliguei e-mails" sem efeito).

#### Testes existentes
Unit do catálogo (efetivas × planejadas); teste de UI do Admin (badge "Planejada", sem toggle).

#### Bloqueia venda da V1?
Não (resolvido nesta fase).

### Regra: Kill switch de job operacional

#### Intuito
Pausar um job recorrente (ex.: detecção de alertas) sem deploy.

#### Status
✅ Implementada (ADR-046/048)

#### Aplicação
Worker: cada job (recuperação de carrinho, consistência diária, detecção de alertas, reconciliação diária, limpeza de idempotência) checa sua flag no início e pula quando desligada.

#### Comportamento esperado
Desligar a flag pausa o job; ligar volta a executar no próximo agendamento.

#### Risco se falhar
Job continua rodando indevidamente (carga/efeitos colaterais).

#### Testes faltantes
Teste de "job pulado quando flag off" (worker).

#### Bloqueia venda da V1?
Não.

---

## Bloco: Administração e Segurança

### Regra: Confirmação reforçada em ações destrutivas do admin

#### Intuito
Reduzir erro humano em cancelar/estornar/ajustar estoque.

#### Status
✅ Implementada (ADR-044)

#### Aplicação
Backend exige motivo + número do pedido em cancelamento/estorno admin; `xmin` no produto; nota em alerta crítico. Admin: `DangerousActionDialog`.

#### Mensagem admin
"Confirmação inválida. Digite o número do pedido (X) para cancelar." (`confirmation_required`) / "Informe o motivo." (`reason_required`)

#### Bloqueia venda da V1?
Não.

### Regra: RBAC por papel + auditoria imutável

#### Status
✅ Implementada (ADR-031/032/...)

#### Aplicação
`Permission` + `RolePermissions`; `AdminAuditLog` imutável; segregação Auditor (só leitura).

#### Bloqueia venda da V1?
Não.

---

## Bloco: LGPD / Privacidade

### Regra: Consentimento, exclusão com aprovação e anonimização

#### Intuito
Conformidade inicial: transparência, consentimento, direito de exclusão.

#### Status
✅ Implementada (ADR-045)

#### Aplicação
Backend `DataPrivacyRequest` + anonimização idempotente (preserva pedidos/pagamentos/auditoria). Store: cadastro com aceite + opt-in marketing; `/account/privacy`. Admin: tela Privacidade/LGPD (aprovar/rejeitar).

#### Mensagem cliente
"Solicitação registrada. Você será avisado quando for concluída." / digitar `EXCLUIR MINHA CONTA`.

#### Mensagem admin
Aprovação/rejeição com motivo obrigatório.

#### Observação (revisão)
Telefone é mascarado por **placeholder** (coluna NOT NULL), não nulo — comportamento documentado e LGPD-aceitável; tornar nullable fica no roadmap (migration de risco baixo benefício).

#### Bloqueia venda da V1?
Não.

### Regra: Exportação completa dos dados do próprio titular (art. 18)

#### Status
⛔ Ausente (roadmap)

#### Comportamento esperado (futuro)
Titular solicita e recebe a portabilidade completa dos próprios dados.

#### Risco se faltar
Exposição a pedido formal de portabilidade. V1 cobre exclusão/anonimização, consentimento e transparência — base aceitável.

#### Bloqueia venda da V1?
Não — documentado como evolução.

---

## Bloco: Exportação de dados (Admin)

### Regra: Exportar Pedidos/Clientes/Produtos respeitando RBAC e LGPD

#### Status
✅ Implementada (ADR-047)

#### Aplicação
Backend `AdminDataExportService` + writers CSV/XLSX; RBAC `Export*` dedicado (Auditor sem export); CPF só Administrator; cliente anonimizado mascarado inclusive nos pedidos; tudo auditado.

#### Mensagem admin
"Refine os filtros e tente novamente." (`export_limit_exceeded`) / "Informe o período inicial e final para exportar pedidos."

#### Bloqueia venda da V1?
Não.

---

## Bloco: Mensagens e UX (transparência)

### Regra: Toda falha de negócio tem mensagem humana e `code` estável

#### Intuito
Cliente/operador entendem o que aconteceu e o que fazer; frontend reage por `code`, não por texto.

#### Status
🟡 Parcial

#### Aplicação
`GlobalExceptionHandler` mapeia `BusinessRuleException`/`FeatureDisabledException` para ProblemDetails com `code`. Cobertos: `confirmation_required`, `reason_required`, `note_required`, `stock_conflict`, `refund_already_pending`, `already_refunded`, `order_already_shipped`, `feature_disabled`, `feature_not_implemented`, `export_limit_exceeded`. **Lacuna**: erros de validação genérica (FluentValidation) e alguns 404/409 ainda dependem de texto.

#### Risco se falhar
Mensagem técnica/stack trace para o cliente; atrito e suporte.

#### Testes faltantes
Varredura de mensagens (sem stack trace) e cobertura de `code` por caso.

#### Bloqueia venda da V1?
Não — recomendado refinar na Fase 4.

---

## Pendências e roadmap (não bloqueiam a V1)

| Item | Tipo | Severidade | Fase recomendada |
|---|---|---|---|
| Exportação LGPD do próprio titular | Segurança/LGPD | Média | Pós-V1 |
| Webhook de pagamento real + reprocessamento | Integração | Alta (só com gateway real) | Pós-V1 |
| Telefone anonimizado → nullable | LGPD | Baixa | Pós-V1 |
| Varredura completa de mensagens/`code` | UX/Mensagem | Média | Fase 4 |
| Suíte E2E (Playwright) | Teste | Média | Fase 3 (`docs/testing/e2e-plan.md`) |
| Teste "job pulado quando flag off" | Teste | Baixa | Fase 3 |
