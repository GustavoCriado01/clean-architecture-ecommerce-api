# Fase 4 — Infrastructure

> **Status: CONCLUÍDA E VALIDADA EM RUNTIME (2026-05-10).** DbContext + 7 EntityTypeConfigurations + 7 repositórios + UoW + 5 serviços externos + Options Pattern + health check de storage + migration inicial. Build 6/6 verde, 141 testes verdes. Migration `InitialCreate` **aplicada** num PostgreSQL 16 real (container `store-postgres`); 10 tabelas + 14 índices custom criados; `__EFMigrationsHistory` populado.

## Objetivo

Implementar os detalhes técnicos: banco, EF Core, migrations, repositórios e integrações externas.

Infrastructure pode depender de Application e Domain.

## Banco de dados

- [x] Criar StoreDbContext.
- [x] Criar DbSets (Products, Categories, Customers, Carts, Orders, Payments, Coupons).
- [x] Criar EntityTypeConfigurations (todas em `Persistence/Configurations/`).
- [x] Configurar Product. (Sku como ValueConverter + unique; Price/PromotionalPrice como OwnsOne Money)
- [x] Configurar Category. (Slug unique)
- [x] Configurar Customer. (Email como ValueConverter + unique; OwnsMany de CustomerAddresses)
- [x] Configurar Address. (OwnsOne dentro de CustomerAddress e Order.ShippingAddress)
- [x] Configurar Cart. (OwnsMany de CartItems; OwnsOne UnitPrice)
- [x] Configurar Order. (OwnsOne ShippingAddress + 4 Money + OwnsMany OrderItems)
- [x] Configurar Payment. (OwnsOne Amount; status int; timestamp with time zone)
- [x] Configurar Coupon. (Code unique; OwnsOne MinOrderAmount **opcional**; ExpiresAt timestamptz)
- [x] Configurar índices. (Slug, Sku, Email, OrderNumber, Code = unique; CategoryId, CustomerId, OrderId, ProductId em owned tables = não-unique)
- [x] Configurar constraints. (HasMaxLength em todas as strings; IsRequired conforme modelo)
- [x] Configurar precisão decimal. (Money.Amount = `numeric(18,2)`; Money.Currency = `varchar(3)`; Coupon.Value = `numeric(18,2)`)
- [x] Configurar relacionamentos. (OwnsMany via FK shadow; Product.CategoryId como FK não-mapeado — sem navigation; aceitável p/ MVP)
- [x] Criar migration inicial. (`Persistence/Migrations/20260509214634_InitialCreate.cs` — 10 tabelas + 14 índices)
- [x] Aplicar migration no PostgreSQL. (Aplicada em 2026-05-10 contra container `store-postgres` (postgres:16-alpine, port 5432). Tabelas confirmadas via `\dt`; `__EFMigrationsHistory` registra `20260509214634_InitialCreate` com ProductVersion 8.0.10.)

## Repositórios

- [x] ProductRepository (GetById, ExistsBySku, List paginado, Search com `EF.Functions.ILike`)
- [x] CategoryRepository
- [x] CustomerRepository
- [x] CartRepository
- [x] OrderRepository (paginação por CreatedAt desc)
- [x] PaymentRepository
- [x] CouponRepository
- [x] UnitOfWork (justificado)

## Integrações externas

### CEP

- [x] Implementar IZipCodeService.
- [x] Usar ViaCEP. (`HttpClient` configurado por `IHttpClientFactory`)
- [x] Tratar CEP inválido. (sanitiza dígitos; <8 → null)
- [x] Tratar erro externo. (404 → null; HttpRequestException logado e devolve null)
- [x] Tratar timeout. (TimeSpan configurável; TaskCanceledException logado e devolve null)
- [x] Não vazar contrato externo para Application/Domain. (`ViaCepResponse` é `internal`)

### Frete

- [x] Implementar IShippingService.
- [x] Criar regra inicial de frete configurável. (`ShippingOptions.BaseCost` + `PerItemCost`)
- [~] Permitir frete grátis acima de valor configurável. **Modificado para QUANTIDADE** (`FreeAboveQuantity`) porque o contrato `IShippingService.CalculateAsync` não recebe subtotal — alterar exigiria editar Phase 3.
- [~] Retornar prazo estimado. **Não exposto no MVP**: `EstimatedDays` está nas Options mas o contrato atual devolve apenas `Money`. Fica como pronto para futura extensão.

### Pagamento

- [x] Implementar IPaymentGateway fake.
- [x] Simular pagamento aprovado. (`Mode = AlwaysApprove`)
- [x] Simular pagamento recusado. (`Mode = AlwaysRefuse`; reason = "Cartão recusado pela emissora (fake).")
- [x] Registrar TransactionId fake. (`FAKE-{Guid.NewGuid():N}`)

### Storage

- [x] Implementar IFileStorageService.
- [x] Implementar LocalFileStorageService. (path traversal protegido em `DeleteAsync`)
- [x] Implementar AzureBlobStorageService. (usa `BlobServiceClient`; registrado se `Storage:Provider=AzureBlob`)
- [x] Validar container. (Azure: `CreateIfNotExistsAsync` no upload)
- [x] Retornar URL/path do arquivo. (Local: `PublicBaseUrl` ou `file://`; Azure: `blob.Uri`)
- [x] Permitir deletar arquivo.

## Configurações

- [x] Configurar Options Pattern.
- [N/A] JwtSettings. (Fase 5)
- [x] StorageOptions. (Provider, LocalBasePath, PublicBaseUrl, AzureConnectionString, AzureContainer)
- [x] ExternalApisSettings. (Coberto por `ViaCepOptions`)
- [x] ShippingOptions.
- [x] PaymentGatewayOptions.
- [N/A] CorsSettings. (Fase 5)

## Observabilidade

- [x] Configurar Serilog. (Mantido da Fase 1 — `UseSerilog` + `ReadFrom.Configuration` em Program.cs; já estava completo)
- [x] Logs estruturados. (Console sink com `outputTemplate`; ViaCEP loga com `{ZipCode}` estruturado)
- [x] Health check PostgreSQL. (já existia da Fase 1 via `AddNpgSql`)
- [x] Health check storage. (`LocalStorageHealthCheck` adicionado via `AddInfrastructureHealthChecks`)
- [N/A] CorrelationId. (Fica para Fase 5 — exige middleware na Api)

## Critérios de aceite

- [x] Migrations funcionam. (Geração ok + aplicação em runtime confirmada)
- [x] PostgreSQL sobe via Docker. (Container `store-postgres` rodando — 2026-05-10; subido via `docker run` porque o plugin `docker compose` não está instalado no host)
- [x] API consegue conectar no banco. (`dotnet ef database update` validou conexão + migração; runtime da API ainda não testado por não haver controllers — Fase 5)
- [x] Repositórios concretos implementam interfaces.
- [x] Integrações externas estão atrás de interfaces.
- [x] Infrastructure não vaza para Domain. (Domain/Application continuam sem referência a EF/Azure/HttpClient)
- [x] Build passa. (6/6 projetos, 0 erros, 0 avisos)

## Decisões e ajustes técnicos desta fase

- **PascalCase nas tabelas** (padrão EF Core sem `EFCore.NamingConventions`). PostgreSQL preserva as identidades quoted. Trade-off: queries SQL diretas em psql exigem aspas.
- **`DateTimeOffset` solicitado vs `DateTime` no Domain**: como o Domain usa `DateTime` (decisão da Fase 2), persisto como `timestamp with time zone`. Npgsql converte preservando UTC. Mudar para `DateTimeOffset` exigiria editar Phase 2.
- **`Coupon.MinOrderAmount` (Money?)** mapeado com `Navigation(...).IsRequired(false)` — colunas `MinOrderAmount_Amount` / `MinOrderAmount_Currency` ficam nulláveis na mesma tabela.
- **`Product.CategoryId` sem navigation** — apenas FK como property + index. Repos não fazem `Include(Category)`; consultas que precisam de categoria devem fazer `JOIN` explícito ou usar query repository (Fase 5+).
- **EF discovery + validators internos**: `AddValidatorsFromAssembly` precisou do flag `includeInternalTypes: true` (validators são `internal sealed`). Ajuste em `Store.Application.DependencyInjection.cs`.
- **`IDesignTimeDbContextFactory<StoreDbContext>`** criado para que `dotnet ef` não precise instanciar todo o host. Lê env var `ConnectionStrings__DefaultConnection`; cai num fallback `Host=localhost;...` que basta para o provider Npgsql planejar a migration.
- **`Microsoft.Extensions.Diagnostics.HealthChecks` 8.0.10** adicionado em `Store.Infrastructure.csproj` para hospedar `LocalStorageHealthCheck`.
- **`Microsoft.EntityFrameworkCore.Design` 8.0.10** adicionado em `Store.Api.csproj` (exigência do `dotnet ef`).
- **Serilog continua sem alteração** — config já estava completa desde a Fase 1.

## Próximos passos (próxima fase)

Avançar para **Fase 5 — API**:
1. Controllers/Endpoints por agregado.
2. Middleware de tratamento global de exceções (DomainException, NotFoundException, FluentValidation.ValidationException).
3. Configurar JWT.
4. Configurar Swagger com JWT.
5. Configurar CORS.
6. Implementar `ICurrentUserService` em Store.Api (precisa de `IHttpContextAccessor`).

> Antes de iniciar Fase 5, recomenda-se subir `docker compose up -d` e rodar `dotnet ef database update` para validar o schema em runtime.

## Prompt para o Claude Code

```text
Implemente a Fase 4 Infrastructure.

Crie DbContext, configurações EF Core, repositórios, migration inicial e serviços externos.
Use PostgreSQL com Code First.
Implemente ViaCEP, storage local/fake e preparação para Azure Blob Storage.
Ao final, rode dotnet build, gere migration e atualize os checklists e 99-PROGRESSO.md.
```
