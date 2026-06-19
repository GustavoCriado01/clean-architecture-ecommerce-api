# Store.DbReset

Console DEV-only que limpa o banco preservando o admin para testes manuais limpos.

## Garantias

- **Aborta** se `ASPNETCORE_ENVIRONMENT != Development`.
- Pede confirmação interativa (`reset`) a menos que `--yes` seja passado.
- Roda os DELETEs dentro de **uma única transação** — falha em qualquer comando reverte tudo.
- **Preserva**: `Products`, `Categories`, `EmailTemplates`, `__EFMigrationsHistory`, e o schema `hangfire`.
- **Preserva** `Customers WHERE Role = 'Admin'` por padrão. Use `--no-keep-admin` para apagar tudo.

## Uso

```bash
export DOTNET_ROOT=$HOME/.local/dotnet
export PATH=$HOME/.local/dotnet:$HOME/.dotnet/tools:$PATH
export ASPNETCORE_ENVIRONMENT=Development

# preserva admin (default), pede confirmação
dotnet run --project tools/Store.DbReset

# sem confirmação
dotnet run --project tools/Store.DbReset -- --yes

# também apaga o admin (use com cuidado)
dotnet run --project tools/Store.DbReset -- --yes --no-keep-admin
```

A connection string é lida de `src/Store.Api/appsettings.Development.json` (chave `ConnectionStrings:DefaultConnection`) ou da env var `ConnectionStrings__DefaultConnection`.

## Ordem do DELETE

```
CartItems  →  Payments  →  OrderItems  →  OrderStatusHistory  →  Orders
            →  Carts    →  CustomerAddresses  →  Customers (não-admin)
            →  Coupons
```

Respeita as foreign keys do schema (`store` Postgres). A próxima migration que adicionar `SavedPaymentMethods` (Fase 14 — Etapa 8) deve ser refletida aqui também, na frente de `Customers`.
