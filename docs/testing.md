# Estratégia de testes

O projeto tem **310 testes verdes**: **244 unitários** + **66 de integração**. Estrutura piramidal clássica: base larga de testes de Domain/Application (rápidos, em memória) e camada de integração end-to-end contra Postgres real via Testcontainers.

## Pirâmide

```
                   ┌──────────────────────────┐
                   │  Integração (66)         │   end-to-end via HTTP
                   │  Postgres real (TC)      │   slow, mas real
                   └──────────────────────────┘
                ┌────────────────────────────────┐
                │  Application — handlers/       │   sem DB, sem HTTP
                │  validators (Fase 6 Bloco A)   │   rápido
                └────────────────────────────────┘
        ┌──────────────────────────────────────────────┐
        │  Domain — entidades, VOs, invariantes        │   nanosegundos
        │  (Fase 2 + Fase 6 Bloco A)                   │   sem dependências
        └──────────────────────────────────────────────┘
```

### Unitários (244)

- `tests/Store.UnitTests/Domain/` — entidades raiz (Product, Category, Customer, Cart, Order, Payment, Coupon) e Value Objects (Money, Email, Sku, Address). Testam invariantes (preço > 0, slug único de categoria, transições de status de pedido, validação de cupom expirado, etc.). **Sem dependências externas.**
- `tests/Store.UnitTests/Application/` — handlers e validators FluentValidation por agregado (Carts, Customers, Orders, Payments, Products). Mocks de repositório/serviços via NSubstitute. **Sem DbContext, sem HTTP.**

Tempo de execução: **~250 ms** para os 244 testes.

### Integração (66)

- `tests/Store.IntegrationTests/Api/` — endpoints por agregado (Categories, Products, Customers, Carts, Orders, Payments, Health, Auth) + um fluxo end-to-end completo (`EndToEndFlowTests.cs`): cadastra cliente → cria carrinho → adiciona itens → calcula frete → aplica cupom → cria pedido → cria pagamento → aprova pagamento → consulta pedido finalizado.
- `tests/Store.IntegrationTests/Persistence/MigrationsSmokeTests.cs` — verifica que `__EFMigrationsHistory` contém `InitialCreate` e que as 10 tabelas do schema foram criadas.

Tempo de execução: **~6 s** (com Postgres rodando via Testcontainers).

## Stack de testes

| Pacote | Versão | Uso |
|---|---|---|
| `xunit` | 2.4.2 | Runner + atributos (`[Fact]`, `[Theory]`, `IClassFixture`, `ICollectionFixture`) |
| `xunit.runner.visualstudio` | 2.4.5 | Integração com `dotnet test` / VS Test |
| `FluentAssertions` | 6.12.1 | Asserções legíveis (`result.Should().Be(...)`) |
| `NSubstitute` | 5.3.0 | Mocks de interfaces (handlers, services externos) |
| `Microsoft.AspNetCore.Mvc.Testing` | 8.0.10 | `WebApplicationFactory<Program>` para subir a API in-process |
| `Testcontainers.PostgreSql` | 3.10.0 | Container `postgres:16-alpine` por sessão de teste |
| `coverlet.collector` | 6.0.0 | Cobertura opcional |

Versões no `tests/Store.UnitTests/Store.UnitTests.csproj` e `tests/Store.IntegrationTests/Store.IntegrationTests.csproj`.

## NSubstitute (mocking)

Substitui interfaces de `Application.Abstractions` (repositórios, `IZipCodeService`, `IShippingService`, `IPaymentGateway`, `ICurrentUserService`, `IDateTimeProvider`). Exemplo no teste de um handler:

```csharp
var repo = Substitute.For<IProductRepository>();
repo.GetByIdAsync(productId, Arg.Any<CancellationToken>())
    .Returns(product);

var handler = new GetProductByIdQueryHandler(repo, new GetProductByIdQueryValidator());

var result = await handler.HandleAsync(new GetProductByIdQuery(productId), CancellationToken.None);

result.Should().NotBeNull();
result.Id.Should().Be(productId);
```

Não há `Moq` — escolha consciente para uniformizar com FluentAssertions e evitar dois frameworks de mock.

## FluentAssertions

Assertions legíveis e com mensagens informativas no fail:

```csharp
order.Status.Should().Be(OrderStatus.Paid);
order.Items.Should().HaveCount(3);
order.Total.Amount.Should().BeApproximately(123.45m, precision: 0.01m);

Func<Action> act = () => product.SetPrice(Money.Of(-1, "BRL"));
act.Should().Throw<DomainException>().WithMessage("*positivo*");
```

## Testes de integração — infraestrutura

Toda a infraestrutura de integração vive em `tests/Store.IntegrationTests/Infrastructure/`:

```
Infrastructure/
├── PostgresFixture.cs           — Testcontainers + migração
├── CustomWebApplicationFactory  — WebApplicationFactory<Program> com env vars
├── IntegrationTestBase.cs       — base class: helpers HTTP, AsAdmin/AsCustomer, factories
├── IntegrationCollection.cs     — [CollectionDefinition] compartilha PostgresFixture
├── AuthTokenHelper.cs           — emite JWT com a mesma chave do Factory
└── Fakes/FakeZipCodeService.cs  — substitui ViaCep
```

### `PostgresFixture`

Sobe **um único container** Postgres por execução, aplica todas as migrations e mantém o banco até o final dos testes.

```csharp
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("store_test")
        .WithUsername("store_test")
        .WithPassword("store_test")
        .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<StoreDbContext>()
            .UseNpgsql(ConnectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(StoreDbContext).Assembly.FullName))
            .Options;

        await using var db = new StoreDbContext(options);
        await db.Database.MigrateAsync();
    }
}
```

`IntegrationCollection` aplica `ICollectionFixture<PostgresFixture>`: todas as classes de teste no grupo `[Collection("Integration")]` compartilham o **mesmo** container, evitando overhead de subir Postgres por classe.

### Sem reset entre testes — GUIDs únicos no lugar

**Não há `Respawn`** nem `TRUNCATE` entre testes. O banco vai acumulando registros ao longo da sessão. Para evitar colisões de chave única (`Email`, `Slug`, `Sku`, `OrderNumber`), todos os helpers geram identificadores únicos por teste:

```csharp
protected static string UniqueSlug(string prefix = "cat") =>
    $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(50, prefix.Length + 33)];

protected static string UniqueSku(string prefix = "SKU") =>
    $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(32, prefix.Length + 25)].ToUpperInvariant();

protected static string UniqueEmail(string prefix = "user") =>
    $"{prefix}-{Guid.NewGuid():N}@example.com";
```

Esta decisão é deliberada — ver [decisions.md](decisions.md) seção "GUIDs únicos no lugar de Respawn".

### `CustomWebApplicationFactory`

Sobe a `Program` da `Store.Api` in-process apontando para o Postgres do fixture e injeta um `FakeZipCodeService` no lugar do ViaCep real.

Configura via env vars **antes** do `WebApplication.CreateBuilder` rodar (a ordem importa porque `Program.cs` lê configuração com `Get<>()` imediatamente):

```csharp
Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _postgres.ConnectionString);
Environment.SetEnvironmentVariable("Jwt__Issuer", TestJwtIssuer);     // "Store.Api"
Environment.SetEnvironmentVariable("Jwt__Audience", TestJwtAudience); // "Store.Clients"
Environment.SetEnvironmentVariable("Jwt__Key", TestJwtKey);           // 64 bytes determinísticos
Environment.SetEnvironmentVariable("Storage__Provider", "Local");
Environment.SetEnvironmentVariable("Storage__LocalBasePath", _storageDir); // tmp por instância
```

Ambiente fixado em `Development` para habilitar Swagger e `DevAuthController` quando aplicável. `IZipCodeService` é substituído via `ConfigureServices` por um fake determinístico (não chama HTTP real).

### `AuthTokenHelper` + `IntegrationTestBase`

`AuthTokenHelper.IssueToken(role, userId, email)` assina um JWT com a **mesma chave HS256** que o `Factory` injetou — não passa por `DevAuthController` nem pela rede.

`IntegrationTestBase` expõe atalhos:

```csharp
AsAdmin(userId);              // Authorization: Bearer <token Admin>
AsCustomer(userId, email);    // Authorization: Bearer <token Customer>
Anonymous();                  // remove Authorization
```

Mais helpers de criação rápida de fixtures de domínio (categoria, produto, cliente, endereço, carrinho, pedido) com troca temporária de role e restore — base limpa para escrever cenários sem boilerplate.

### Testes que usam o padrão

Todas as classes de `tests/Store.IntegrationTests/Api/` herdam de `IntegrationTestBase` e declaram `[Collection(IntegrationCollection.Name)]`:

```csharp
[Collection(IntegrationCollection.Name)]
public sealed class OrdersEndpointsTests : IntegrationTestBase
{
    public OrdersEndpointsTests(PostgresFixture postgres) : base(postgres) { }

    [Fact]
    public async Task Create_order_from_cart_returns_201()
    {
        var customerId = await RegisterCustomerAsync();
        var addressId = await AddAddressAsync(customerId);
        var categoryId = await CreateCategoryAsAdminAsync();
        var productId = await CreateProductAsAdminAsync(categoryId);

        var cartId = await CreateCartAsCustomerAsync(customerId);
        await AddCartItemAsync(customerId, cartId, productId, quantity: 2);

        var orderId = await CreateOrderAsCustomerAsync(customerId, cartId, addressId);

        orderId.Should().NotBe(Guid.Empty);
    }
}
```

## Como rodar

Pré-requisitos:

- **.NET 8 SDK** (8.0.x).
- **Docker** rodando (necessário só para integração — Testcontainers).

```bash
# Build (verde, 0 warnings)
dotnet build Store.sln --nologo

# Unitários — não precisa de Docker
dotnet test tests/Store.UnitTests/Store.UnitTests.csproj --nologo

# Integração — Docker precisa estar rodando
dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj --nologo

# Tudo de uma vez
dotnet test Store.sln --nologo

# Com filtro
dotnet test tests/Store.IntegrationTests/Store.IntegrationTests.csproj \
  --filter "FullyQualifiedName~OrdersEndpointsTests" --nologo

# Com cobertura (coverlet)
dotnet test tests/Store.UnitTests/Store.UnitTests.csproj \
  --collect:"XPlat Code Coverage" --nologo
```

## Cuidados com Docker e Testcontainers

1. **Docker precisa estar rodando** para os 66 testes de integração. Sem Docker, eles falham no `InitializeAsync` do `PostgresFixture` com `Testcontainers... Docker daemon not available`.
2. **Primeira execução** baixa a imagem `postgres:16-alpine` (~80 MB) — pode levar segundos a mais.
3. **Ryuk** (cleanup container do Testcontainers) e o container Postgres ficam ativos durante a sessão e são parados ao fim. Em CI/CD com Docker-in-Docker, prefira `TESTCONTAINERS_RYUK_DISABLED=true` se a infra de runner cuida do cleanup.
4. **Porta dinâmica** — o Testcontainers escolhe uma porta livre, então não há conflito com o Postgres do `docker-compose.yml` (porta 5432). Os dois podem rodar simultaneamente.
5. **Performance local** — o overhead típico do container é ~3 s na inicialização. Os 66 testes rodam em ~6 s no total (compartilhando o mesmo container via `IntegrationCollection`).
6. **macOS / Windows** — Docker Desktop ok. **Linux** — usa o socket UNIX do daemon (`/var/run/docker.sock`). O usuário precisa pertencer ao grupo `docker`.
7. **CI** — em pipelines com runner Linux, basta o Docker estar disponível. GitHub Actions tem Docker pré-instalado em `ubuntu-latest`.
8. **Memória** — o container Postgres consome ~30 MB durante os testes. Negligível.

## O que não está coberto (intencional)

- **Testes de performance / carga** — fora do escopo. Sugestão: k6 ou NBomber.
- **Snapshot testing de Swagger** — não há baseline; a estabilidade dos 33 paths é verificada implicitamente pelos testes de endpoints.
- **Testes de UI / E2E completo via browser** — não há frontend neste repositório.
- **Mutation testing** — não rodado (Stryker.NET é opcional).

## Convenções

- **Nome do arquivo de teste** segue o que está sendo testado (`OrdersEndpointsTests`, `CreateOrderFromCartCommandHandlerTests`, etc.).
- **Naming dos testes** — frases que descrevem o cenário e o resultado esperado (`Create_order_from_cart_returns_201`).
- **Arrange/Act/Assert** explícito (linhas em branco entre os blocos quando o teste cresce).
- **1 asserção principal por teste** quando possível; várias asserções no mesmo `Should()` (ex.: `Match` em objeto) são aceitáveis.
- Sem `Sleep` / `Thread.Sleep` — usar `await` em tudo.
