# Store.Worker

Serviço de background da loja. Roda o **servidor Hangfire** (PostgreSQL, schema `hangfire`)
e compartilha `Store.Application` + `Store.Infrastructure` com a API.

## Responsabilidades

- **Fila `emails`** (prioritária): processa `SendEmailJob.SendEmailAsync(emailLogId)` —
  carrega o `EmailLog` + template, renderiza e envia pelo `IEmailProvider`
  (`Fake` em dev, `Resend` em produção). Ver [`docs/EMAILS.md`](../../docs/EMAILS.md).
- **Jobs recorrentes** (cron em `America/Sao_Paulo`):
  - `low-stock-daily` — `0 6 * * *` → relatório de estoque baixo ao admin.
  - `commercial-summary-daily` — `0 22 * * *` → resumo comercial do dia ao admin.
  - `abandoned-cart-recovery` — `*/30 * * * *` → e-mail de recuperação de carrinho
    abandonado (ver [`docs/abandoned-cart.md`](../../docs/abandoned-cart.md)). Configurável
    em `Jobs:AbandonedCart` (desligável via `Enabled=false`).
- **Dashboard** em `/hangfire` (liberado em Dev; em produção exige basic-auth).
- `GET /health` → 200.

A API apenas **enfileira** (registra o cliente Hangfire, sem servidor); quem **processa**
as filas `emails` + `default` é este Worker. Use a **mesma** connection string da API.

## Configuração

Mesma seção `Email` da API (ver [`docs/EMAILS.md`](../../docs/EMAILS.md)). Para envio real,
o Worker precisa de `Email__Provider=Resend` + `Email__Resend__ApiKey` (por env/secret —
**nunca** versionar a chave).

| Chave | Descrição |
|---|---|
| `ConnectionStrings__DefaultConnection` | Postgres (igual ao da API) |
| `Email__*` | Provider/From/Resend (ver docs/EMAILS.md) |
| `Jobs__LowStockThreshold` | Limite de estoque baixo (default 5) |
| `Hangfire__Dashboard__Username` / `__Password` | Protegem o dashboard em produção |

## Rodar

```bash
dotnet run --project src/Store.Worker        # sobe em :5300, dashboard em /hangfire
dotnet build src/Store.Worker/Store.Worker.csproj
```

> O schema `hangfire` é criado automaticamente no primeiro boot
> (`PrepareSchemaIfNecessary`). Aplique as migrations do app (`dotnet ef database update`)
> antes de subir, pois o Worker não roda migrations.
