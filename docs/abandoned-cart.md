# Recuperação de carrinho abandonado

Motor que identifica carrinhos abandonados e envia **1 e-mail** de recuperação com
link seguro para o cliente voltar e concluir a compra. Foco em ROI: recupera
receita quase perdida com custo marginal.

> Decisão arquitetural completa: `docs/decisions.md` (**ADR-032**).

## Visão geral do fluxo

```
Cliente monta o carrinho e não finaliza
        │  (Cart.UpdatedAt é tocado a cada interação)
        ▼
Worker (a cada 30 min)  →  IAbandonedCartRecoveryService.ProcessAbandonedCartsAsync
        │  read-model: carrinhos com itens, parados > 1h, cliente com e-mail + opt-in,
        │  sem recuperação prévia
        ▼
Cria AbandonedCartRecovery (Pending) + token seguro  →  índice único em CartId
        ▼
IEmailDispatcher.EnqueueAsync("customer.cart.abandoned", …)  →  status = Sent
        ▼
Cliente clica no link  /cart/recover?token=…  →  GET /api/store/cart/recover  →  ClickedAt
        ▼
Storefront restaura o carrinho local e leva para /cart
        ▼
Cliente finaliza → pedido criado a partir do carrinho → status = Recovered (+ OrderId)
```

## Quando um carrinho é elegível

Tudo avaliado em SQL pelo read-model `IAbandonedCartQueryService`:

- Possui itens;
- `Cart.UpdatedAt < agora − AbandonedAfter` (default 1h);
- Pertence a um cliente com **e-mail conhecido**;
- Cliente com **opt-in** de marketing (`Customer.AcceptsMarketingEmails = true`);
- **Não** possui registro de `AbandonedCartRecovery` (1 e-mail por carrinho nesta v1).

Como o checkout **esvazia** o carrinho (`cart.Clear()`), um carrinho com itens já
implica "ainda não virou pedido". Carrinho anônimo sem e-mail conhecido **não** é
recuperado (nada de captura agressiva de visitante).

## Entidade `AbandonedCartRecovery`

Agregado próprio (tabela `AbandonedCartRecoveries`). Status:
`Pending → Sent → Clicked → Recovered`; terminais alternativos `Expired`,
`Skipped`, `Failed`.

| Campo | Papel |
|---|---|
| `CartId` (único) | Carrinho de origem — 1 recuperação por carrinho (anti-duplicidade). |
| `CustomerId`, `Email` | Destinatário (snapshot do e-mail). |
| `TokenHash` (único) | **Hash SHA-256** do token. O plaintext nunca é persistido. |
| `ExpiresAt` | Expiração do link (default 7 dias). |
| `SentAt`/`ClickedAt`/`RecoveredAt` | Marcos do funil. |
| `RecoveredOrderId` | Pedido que converteu. |
| `AttemptCount`/`LastAttemptAt`/`FailureReason` | Operação/telemetria. |

## Token e link de recuperação

- Token opaco (32 bytes aleatórios, base64url), **sem dados pessoais**; guardamos
  só o **hash SHA-256**.
- Link: `{{websiteUrl}}/cart/recover?token=…` (montado no template; configure
  `Branding:WebsiteUrl` para URL absoluta que funcione em clientes de e-mail).
- `GET /api/store/cart/recover?token=…` (público): valida o token, marca o
  clique e devolve o carrinho. **Inválido → 404; expirado → 410** (mensagens
  amigáveis no storefront, sem vazar dados).

## Worker / Hangfire

Job recorrente `abandoned-cart-recovery` (cron `*/30 * * * *`, fuso
`America/Sao_Paulo`), registrado em `Store.Worker`. Idempotente: o read-model
exclui carrinhos já recuperados e o índice único em `CartId` barra duplicidade
mesmo em concorrência. Falha de envio marca a recuperação como `Failed` sem
derrubar o lote.

## Configuração (`Jobs:AbandonedCart`)

| Chave | Env var | Default |
|---|---|---|
| `Enabled` | `Jobs__AbandonedCart__Enabled` | `true` |
| `AbandonedAfter` | `Jobs__AbandonedCart__AbandonedAfter` | `01:00:00` (1h) |
| `TokenLifetime` | `Jobs__AbandonedCart__TokenLifetime` | `7.00:00:00` (7 dias) |
| `MaxEmailsPerCart` | `Jobs__AbandonedCart__MaxEmailsPerCart` | `1` |
| `BatchSize` | `Jobs__AbandonedCart__BatchSize` | `100` |

Tela de configuração no Admin é **evolução futura** — nesta v1 tudo vem do
appsettings/variáveis de ambiente.

## E-mail

Template white-label `customer.cart.abandoned` (ver `docs/EMAILS.md`): saudação,
lista resumida dos produtos (com thumbnail quando disponível), subtotal
aproximado e CTA **"Continuar minha compra"**. Tom comercial, sem urgência falsa
e **sem cupom** nesta versão.

## Segurança e LGPD

- Só envia para cliente com **e-mail válido** e **opt-in** (`AcceptsMarketingEmails`).
- Token opaco, **hasheado em repouso**, com expiração; o endpoint não expõe
  `CustomerId`/e-mail nem carrinho de terceiros.
- 1 e-mail por carrinho — sem spam. Eventos operacionais ficam em `EmailLogs`
  (não na auditoria administrativa, que é para ações de admin).

## Conversão / métricas (futuro)

A modelagem já guarda os marcos (`Sent`/`Clicked`/`Recovered`/`RecoveredOrderId`)
para evoluir com métricas de enviados, clicados, recuperados, receita recuperada
e taxa de recuperação. Dashboard de ROI, sequência de e-mails, cupom automático,
segmentação e A/B test ficam **fora** desta v1 (a arquitetura não bloqueia).
