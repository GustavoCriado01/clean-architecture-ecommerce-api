# Plano de Testes E2E (Playwright) — Prontidão de Venda da V1

> Plano dos testes ponta a ponta de **navegador** que faltam para a V1. Hoje a cobertura
> automatizada é **803 unit + 300 integração** (backend), **220** (storefront), **162**
> (admin). Falta a camada E2E de navegador que exercita Store + Admin contra a API real.
> Regras: `docs/business-rules.md`. Fluxos: `docs/e2e-flows.md`.

## Objetivo

Garantir que os **fluxos críticos de venda** funcionam ponta a ponta (UI → API → DB) e que
os **controles de segurança/operacionais** (manutenção, kill switch, janela de cancelamento,
RBAC, LGPD) se comportam como o cliente/operador espera — antes de vender para PME.

## Stack proposta

- **Playwright** (`@playwright/test`), TypeScript.
- Alvo: storefront (porta 3000) e admin (porta 5173) contra a **API local** (8080) com
  Postgres em container (`store-pg`). Ver memória "Subir stack local completo".
- Dados: seed por API (mesmos helpers conceituais dos testes de integração) + reset entre specs.
- CI: rodar em headless; smoke subset em cada PR, suíte completa noturna.

## Pré-condições / ambiente

1. `docker start store-pg` e `dotnet ef database update`.
2. API: `--no-launch-profile --urls http://localhost:8080`.
3. Storefront em 3000, admin em 5173 (envs apontando para 8080).
4. Usuário admin seedado; helper para criar cliente + produto + categoria.

## Suítes e cenários

### S1 — Compra completa (storefront) · Prioridade ALTA · bloqueante de qualidade
- Cliente adiciona produto, finaliza checkout (endereço/frete/cupom), confirma, paga
  (aprovação simulada), vê sucesso e o pedido em "meus pedidos".
- Asserts: pedido criado, carrinho esvaziado, total correto, status evolui.

### S2 — Loja em manutenção / checkout desligado · ALTA
- Admin liga `Store.MaintenanceModeEnabled` (ou desliga `Store.CheckoutEnabled`).
- Storefront: banner de manutenção visível; adicionar ao carrinho e checkout desabilitados.
- Tentativa forçada de `POST /api/orders` → 409 `feature_disabled`.
- Restaurar flag ao final.

### S3 — Janela de cancelamento do cliente · ALTA
- Pedido antes do envio: botão "Cancelar" visível, cancela com sucesso.
- Pedido após `Shipped`: botão ausente; chamada direta → 409 `order_already_shipped` com a
  mensagem de suporte.

### S4 — Idempotência de checkout (duplo clique) · MÉDIA
- Disparar "Confirmar pedido" duas vezes rápido → um único pedido.

### S5 — Cupom e frete · MÉDIA
- Cupom válido aplica desconto (≤ subtotal); inválido mostra mensagem.
- Provider de frete fora → frete estimado com aviso.

### S6 — Admin: ciclo de vida do pedido · ALTA
- Aprovar pagamento → Preparing → Shipped → Delivered.
- Cancelar/estornar exige motivo + número do pedido (confirmação reforçada).

### S7 — Admin: Controles Operacionais (flags) · ALTA
- Flag efetiva: ligar/desligar exige motivo e persiste.
- Flag planejada: badge "Planejada", sem toggle; alterar via API → 409 `feature_not_implemented`.
- Auditor: somente leitura.

### S8 — Admin: Exportação (RBAC + LGPD + limite) · MÉDIA
- Export CSV/XLSX de pedidos com período; CPF só para Administrator; cliente anonimizado
  mascarado; estouro de limite → 409 `export_limit_exceeded`.

### S9 — LGPD ponta a ponta · MÉDIA
- Cliente solicita exclusão (`EXCLUIR MINHA CONTA`) → admin aprova → cliente não loga mais;
  pedidos preservados/anonimizados.

### S10 — Mensagens profissionais · MÉDIA
- Em erros de negócio, a UI mostra mensagem humana (sem stack trace) e reage ao `code`.

## Gaps de teste fora do E2E de navegador (complementares)
- **Worker:** teste unit/integração "job pulado quando a flag está desligada" (5 jobs).
- **API:** integração do 409 `feature_not_implemented` ao alterar flag planejada.

## Faseamento sugerido
1. Infra Playwright + S1, S2, S3, S6, S7 (críticos de venda).
2. S4, S5, S8, S9.
3. S10 + complementares (worker/flag-skip, feature_not_implemented).

## Critério de "pronto para vender" (qualidade E2E)
- S1, S2, S3, S6, S7 verdes em CI headless.
- Nenhum fluxo crítico depende apenas de teste manual.
