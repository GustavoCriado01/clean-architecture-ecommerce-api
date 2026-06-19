# Fluxos End-to-End — Store, Admin e Worker

> Mapa dos fluxos ponta a ponta do produto, com o que **já está coberto** por testes, o
> que **falta** e quais gaps **bloqueiam a venda da V1**. Regras detalhadas: `docs/business-rules.md`.
> Plano de testes E2E automatizados: `docs/testing/e2e-plan.md`.
>
> Cobertura atual (automação): **803 unit + 300 integração** (backend), **220** (storefront),
> **162** (admin). E2E de navegador (Playwright) ainda **não** implementado (Fase 3).

## Convenções

- **Camadas tocadas:** Store (cliente), Admin (operador), API (.NET), Worker (jobs), DB.
- **Status de cobertura:** ✅ coberto · 🟡 parcial · ⛔ sem teste automatizado.

---

## 1. Store — Comprar (caminho feliz)

**Passos:** navegar catálogo → ver produto → adicionar ao carrinho → carrinho → checkout
(endereço → frete → cupom) → confirmar pedido → pagamento → sucesso → "meus pedidos".

| Etapa | Regras aplicadas | Cobertura |
|---|---|---|
| Adicionar ao carrinho | estoque disponível; carrinho/manutenção (ADR-046/048) | ✅ unit/UI · ⛔ E2E |
| Checkout cria pedido | reserva de estoque; idempotência; checkout/manutenção | ✅ integração · ⛔ E2E |
| Frete | timeout + fallback estimado | ✅ integração · ⛔ E2E |
| Cupom | percentual 1–100; desconto ≤ subtotal | ✅ unit · ⛔ E2E |
| Pagamento | kill switch; aprovação (simulada na V1) | ✅ integração · ⛔ E2E |
| Esvaziar carrinho | checkout limpa o carrinho | ✅ integração |

**Gaps que bloqueiam V1:** nenhum. **Recomendado:** E2E do caminho feliz (Fase 3).

## 2. Store — Loja em manutenção / checkout desligado

**Passos:** admin liga manutenção (ou desliga checkout) → cliente navega → tenta comprar.

| Verificação | Esperado | Cobertura |
|---|---|---|
| Banner global de manutenção | visível | ⛔ E2E (UI implementada) |
| Adicionar ao carrinho | desabilitado | 🟡 UI · ⛔ E2E |
| Botão checkout no carrinho | desabilitado + aviso | 🟡 UI · ⛔ E2E |
| Backend `POST /api/orders` | 409 `feature_disabled` | ✅ integração |

**Gaps que bloqueiam V1:** nenhum (barreira de servidor coberta). **Recomendado:** E2E de UI.

## 3. Store — Cancelar pedido (janela do cliente)

**Passos:** cliente abre "meus pedidos" → cancela antes do envio (ok) / depois do envio (bloqueado).

| Verificação | Esperado | Cobertura |
|---|---|---|
| Cancelar antes do envio | 204, pedido Canceled, estorno se pago | ✅ integração |
| Cancelar depois de `Shipped` | 409 `order_already_shipped` + mensagem de suporte | ✅ integração |
| Botão "Cancelar" some após envio | escondido | 🟡 lógica (`CANCELABLE_ORDER_STATUSES`) · ⛔ E2E |

**Gaps que bloqueiam V1:** nenhum (resolvido na Fase 1).

## 4. Store — Conta e LGPD

**Passos:** cadastro (aceite termos + opt-in marketing) → minha conta → privacidade →
solicitar exclusão (`EXCLUIR MINHA CONTA`) → cancelar solicitação.

| Etapa | Regra | Cobertura |
|---|---|---|
| Cadastro com aceite | consentimento obrigatório (ADR-045) | ✅ integração/UI · ⛔ E2E |
| Solicitar exclusão | pendência única + confirmação | ✅ integração · ⛔ E2E |
| Marketing on/off | reversível | ✅ UI |

**Gaps que bloqueiam V1:** nenhum. **Roadmap:** exportação do próprio titular (art. 18).

---

## 5. Admin — Ciclo de vida do pedido

**Passos:** login admin → pedidos → aprovar pagamento (simulado) → Preparing → (nota) →
Shipped → Delivered; ou cancelar/estornar com confirmação reforçada.

| Etapa | Regra | Cobertura |
|---|---|---|
| Transições válidas | máquina de estados + invariantes de pagamento | ✅ integração · ⛔ E2E |
| Cancelar/estornar admin | motivo + número do pedido (ADR-044) | ✅ integração |
| `UpdatedAt` reflete atividade | ADR-048 | ✅ unit |

**Gaps que bloqueiam V1:** nenhum.

## 6. Admin — Controles Operacionais (Feature Flags)

**Passos:** login → Controles Operacionais → ligar/desligar flag efetiva (com motivo) →
flag planejada aparece como "Planejada" e não pode ser alterada.

| Verificação | Esperado | Cobertura |
|---|---|---|
| Flag crítica exige motivo + PUT | sim | ✅ UI |
| Flag planejada = badge "Planejada", sem toggle | sim | ✅ UI |
| Alterar flag planejada via API | 409 `feature_not_implemented` | ✅ (backend) · 🟡 sem teste de API dedicado |
| Auditor = somente leitura | sim | ✅ UI |

**Gaps que bloqueiam V1:** nenhum. **Recomendado:** integração do 409 `feature_not_implemented`.

## 7. Admin — Exportação e LGPD

**Passos:** login → pedidos/clientes/produtos → exportar CSV/XLSX → tela Privacidade/LGPD
(aprovar/rejeitar exclusão → anonimização).

| Etapa | Regra | Cobertura |
|---|---|---|
| Export RBAC/LGPD/limite | ADR-047 | ✅ integração/UI |
| Aprovar exclusão → anonimizar | ADR-045 | ✅ integração · ⛔ E2E |

**Gaps que bloqueiam V1:** nenhum.

---

## 8. Worker — Jobs recorrentes

**Passos:** jobs agendados (Hangfire) executam; flag de job desligada pausa a execução.

| Job | Flag (ADR-048) | Cobertura |
|---|---|---|
| Recuperação de carrinho | `Jobs.AbandonedCartRecoveryEnabled` | ✅ integração (motor) · ⛔ teste de "pulo por flag" |
| Consistência diária | `Jobs.ConsistencyCheckEnabled` | ✅ serviço · ⛔ pulo por flag |
| Detecção de alertas | `Jobs.OperationalAlertsDetectionEnabled` | ✅ serviço · ⛔ pulo por flag |
| Reconciliação diária | `Jobs.FinancialReconciliationDailyEnabled` (+config) | ✅ serviço · ⛔ pulo por flag |
| Limpeza de idempotência | `Jobs.IdempotencyCleanupEnabled` | ✅ serviço · ⛔ pulo por flag |
| Expirar aguardando pagamento | (sem flag) | ✅ serviço |
| Retry estorno/frete/reconciliação | (sem flag) | ✅ serviço |

**Gaps que bloqueiam V1:** nenhum. **Recomendado:** teste de "job pulado quando flag off".

---

## Resumo de gaps por bloqueio de venda

| Gap | Bloqueia V1? | Ação |
|---|---|---|
| Falta de E2E de navegador (Playwright) | Não | Fase 3 (`docs/testing/e2e-plan.md`) |
| Teste de "job pulado por flag" | Não | Fase 3 |
| Integração 409 `feature_not_implemented` | Não | Fase 3 |
| Exportação LGPD do titular | Não | Pós-V1 |
| Webhook de pagamento real | Não (V1 usa aprovação simulada) | Pós-V1 |

**Conclusão:** nenhum gap **bloqueia** a venda da V1. Os itens acima são reforços de
qualidade/roadmap.
