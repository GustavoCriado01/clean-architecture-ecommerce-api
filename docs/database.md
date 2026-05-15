# Banco de dados

PostgreSQL 16. EF Core 8 + Npgsql 8. **Code-first** com `EntityTypeConfiguration` por agregado raiz.

## Esquema

10 tabelas geradas pela migration `InitialCreate`:

| Tabela | Origem | Notas |
|---|---|---|
| `Carts` | `Cart` agregado | FK opcional para `Customers` |
| `CartItems` | child de `Cart` | Owned-equivalent persistido como tabela própria; cascade delete |
| `Categories` | `Category` agregado | `Slug` único |
| `Coupons` | `Coupon` agregado | `Code` único |
| `Customers` | `Customer` agregado | `Email` único |
| `CustomerAddresses` | child de `Customer` | Endereços do cliente; 1 principal por vez |
| `Orders` | `Order` agregado | `OrderNumber` único; endereço de entrega serializado inline (Address Value Object) |
| `OrderItems` | child de `Order` | Snapshot do produto no momento do pedido (nome, preço, sku) |
| `Payments` | `Payment` agregado | FK para `Orders` |
| `Products` | `Product` agregado | `Sku` único; FK para `Categories` |

Tabela auxiliar gerenciada pelo EF: `__EFMigrationsHistory`.

## Índices (14 índices custom + PKs)

- `IX_Categories_Slug` (unique)
- `IX_Coupons_Code` (unique)
- `IX_Customers_Email` (unique)
- `IX_Orders_OrderNumber` (unique)
- `IX_Products_Sku` (unique)
- `IX_Products_CategoryId`
- `IX_Orders_CustomerId`
- `IX_Carts_CustomerId`
- `IX_CartItems_CartId`
- `IX_CartItems_ProductId`
- `IX_CustomerAddresses_CustomerId`
- `IX_OrderItems_OrderId`
- `IX_OrderItems_ProductId`
- `IX_Payments_OrderId`

## Value Objects → colunas

| VO | Mapeamento |
|---|---|
| `Money` (Amount + Currency) | Owned type: cada uso vira 2 colunas `{prop}_Amount` (`numeric(18,2)`) + `{prop}_Currency` (`varchar(3)`) |
| `Email` | ValueConverter para `varchar(256)`; comparator de igualdade case-insensitive |
| `Sku` | ValueConverter para `varchar(50)` em maiúsculo |
| `Address` | Owned type: colunas planas `Street/Number/Complement/Neighborhood/City/State/ZipCode/Country` |

Conversões ficam em `src/Store.Infrastructure/Persistence/Conversions/`.

## Migrations

Comandos canônicos:

```bash
# Criar nova migration (a partir do estado atual do modelo)
dotnet ef migrations add <NomeDaMigration> \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Aplicar no banco apontado pela connection string da API
dotnet ef database update \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Reverter para uma migration específica
dotnet ef database update <NomeDaMigration> \
  -p src/Store.Infrastructure \
  -s src/Store.Api

# Gerar script SQL idempotente (útil em CI/CD)
dotnet ef migrations script --idempotent \
  -p src/Store.Infrastructure \
  -s src/Store.Api \
  -o migrations.sql
```

### `DesignTimeDbContextFactory`

A CLI do EF precisa instanciar o `DbContext` sem subir a API. `src/Store.Infrastructure/Persistence/DesignTimeDbContextFactory.cs` provê um factory dedicado que lê uma connection string de fallback. Não é usado em runtime — só pelo `dotnet ef`.

### Migrations em produção

**Não rodar `MigrateAsync` no startup** em ambientes com mais de 1 réplica (App Service Plan com scale-out, Container Apps com `replicas > 1`). Risco de race condition no schema. Rodar manualmente ou via CI/CD com a connection string apropriada:

```bash
dotnet ef database update \
  -p src/Store.Infrastructure \
  -s src/Store.Api \
  --connection "Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require"
```

Em dev local e nos testes de integração (Testcontainers) a migration é aplicada por `PostgresFixture` no startup do container — 1 processo, sem race.

## Connection string

Sempre via `ConnectionStrings__DefaultConnection` (env var). Formato Postgres padrão. SSL obrigatório no Azure Database for PostgreSQL.

Exemplos:

```text
# Dev (Docker compose)
Host=localhost;Port=5432;Database=store;Username=store;Password=store

# Azure
Host=<server>.postgres.database.azure.com;Database=store;Username=<user>;Password=<pwd>;SslMode=Require;Trust Server Certificate=true
```

Detalhes em [cloud-azure.md](cloud-azure.md) seção 3.

## Convenções

- **Nomes** — `PascalCase` para tabelas/colunas (default do EF), exceto onde a convenção PostgreSQL ditar lowercase via configuração explícita.
- **Tipos** — `numeric(18,2)` para Money; `varchar` com tamanho explícito nos VOs; `timestamp with time zone` para `DateTime` (UTC).
- **Deletes** — não há soft-delete; status de domínio (`IsActive` em Product/Category) trata "soft inativo". OrderStatus.Canceled em Order.
- **Foreign keys** — todas com `OnDelete(DeleteBehavior.Cascade)` para children de agregado (`CartItems`, `OrderItems`, `CustomerAddresses`); referências entre agregados (`Order → Customer`, `Product → Category`, `Payment → Order`) usam `Restrict` ou `NoAction` para preservar integridade.

## Health check

`/health/ready` inclui o check `postgres` (via `AspNetCore.HealthChecks.NpgSql`) que executa `SELECT 1;` contra a connection string. Vermelho se o banco estiver indisponível.

## Repositórios e UnitOfWork

Cada repositório (`ProductRepository`, `CategoryRepository`, etc.) recebe o `StoreDbContext` por DI e expõe métodos focados (`GetByIdAsync`, `GetBySlugAsync`, `ListPagedAsync`, etc.). Nenhum método retorna `IQueryable` — Application nunca constrói query.

`UnitOfWork.SaveChangesAsync()` chama `DbContext.SaveChangesAsync()` e é o único commit. Handlers sempre fecham com essa chamada (exceto queries de leitura).
