# Fase 3 — Application Layer

> **Status: CONCLUÍDA (2026-05-09).** Esqueleto + DTOs + mapeamentos + todos os commands/queries/handlers/validators + DI registry. Build verde. 141 testes do Domain continuam aprovados.

## Objetivo

Criar os casos de uso da aplicação, DTOs, validações, contratos e orquestração.

A Application pode conhecer o Domain, mas não pode depender da Infrastructure.

## Tarefas gerais

- [x] Criar DTOs de entrada e saída. (saída como records dedicados; entrada como records dos próprios commands/queries)
- [x] Criar Commands.
- [x] Criar Queries.
- [x] Criar Validators com FluentValidation.
- [x] Criar interfaces de repositórios.
- [x] Criar interfaces de serviços externos.
- [x] Criar use cases ou handlers.
- [x] Criar mapeamentos.
- [x] Criar abstração de paginação (`PaginationRequest`, `PagedResult<T>`).
- [x] Criar padrão de resultado ou tratamento consistente de erros (`NotFoundException` + `FluentValidation.ValidationException` + exceções de domínio bubble-up).

## Interfaces sugeridas

- [x] IProductRepository
- [x] ICategoryRepository
- [x] ICustomerRepository
- [x] ICartRepository
- [x] IOrderRepository
- [x] ICouponRepository
- [x] IUnitOfWork
- [x] IZipCodeService
- [x] IShippingService
- [x] IPaymentGateway
- [x] IFileStorageService
- [x] ICurrentUserService
- [x] IDateTimeProvider

## Produtos

- [x] CreateProduct
- [x] UpdateProduct
- [x] ActivateProduct
- [x] DeactivateProduct
- [x] GetProductById
- [x] ListProducts
- [x] SearchProducts
- [x] UpdateStock (single command com enum `StockAdjustment`)
- [x] UploadProductImage

## Categorias

- [x] CreateCategory
- [x] UpdateCategory
- [x] ActivateCategory
- [x] DeactivateCategory
- [x] GetCategoryBySlug
- [x] ListCategories

## Clientes

- [x] CreateCustomer
- [x] UpdateCustomer
- [x] GetCustomerById
- [x] AddCustomerAddress
- [x] SetMainAddress
- [x] FindAddressByZipCode

## Carrinho

- [x] CreateCart (idempotente)
- [x] GetCart
- [x] AddItemToCart
- [x] UpdateCartItemQuantity
- [x] RemoveCartItem
- [x] ClearCart

## Pedidos

- [x] CreateOrderFromCart (orquestra cart, customer, products, shipping, coupon)
- [x] GetOrderById
- [x] ListCustomerOrders
- [x] ChangeOrderStatus (single command com OrderStatus alvo)
- [x] CancelOrder
- [x] ApplyCoupon — implementado como **query de preview** (`ApplyCouponPreviewQuery`); aplicação real ocorre dentro de `CreateOrderFromCart`
- [x] CalculateShipping

## Pagamentos

- [x] CreatePayment
- [x] SimulatePaymentApproval
- [x] SimulatePaymentRefusal
- [x] UpdateOrderAfterPayment — absorvido dentro de `SimulatePaymentApproval` (mesma transação) para garantir consistência sem dispatcher de eventos

## Validações

- [x] Validar requests de produto.
- [x] Validar requests de categoria.
- [x] Validar requests de cliente.
- [x] Validar requests de carrinho.
- [x] Validar requests de pedido.
- [x] Validar requests de pagamento.
- [x] Validar uploads (content-type whitelist em `UploadProductImageCommandValidator`).

## DTOs de saída

- [x] `Common/Dtos/MoneyDto`
- [x] `Carts/Dtos/{CartDto,CartItemDto}`
- [x] `Categories/Dtos/CategoryDto`
- [x] `Customers/Dtos/{AddressDto,CustomerAddressDto,CustomerDto}`
- [x] `Orders/Dtos/{OrderDto,OrderItemDto,OrderSummaryDto,ShippingQuoteDto,ApplyCouponPreviewDto}`
- [x] `Payments/Dtos/PaymentDto`
- [x] `Products/Dtos/{ProductDto,ProductSummaryDto}`

## Mapeamentos

- [x] `CartMappingConfig`
- [x] `CategoryMappingConfig`
- [x] `CustomerMappingConfig`
- [x] `OrderMappingConfig`
- [x] `PaymentMappingConfig`
- [x] `ProductMappingConfig`
- [x] `MappingExtensions` (`ToDto` para Money/Address/CustomerAddress; `ToDtoOrNull` para Money?)

## Configuração e DI

- [x] Pacotes NuGet (FluentValidation, FluentValidation.DI, Mapster, Microsoft.Extensions.DependencyInjection.Abstractions)
- [x] `DependencyInjection.AddApplication` — registra:
  - validators via `AddValidatorsFromAssembly`
  - mapping configs via `TypeAdapterConfig.GlobalSettings.Scan`
  - handlers via reflexão sobre `ICommandHandler<>`/`<,>` e `IQueryHandler<,>`

## Critérios de aceite

- [x] Application não referencia Infrastructure.
- [x] Application não referencia Api.
- [x] Casos de uso não têm lógica HTTP.
- [x] Casos de uso orquestram domínio e contratos.
- [x] Validations são claras (FluentValidation por command/query, chamada explícita no handler).
- [x] DTOs não vazam entidades de domínio diretamente.
- [x] Build passa (6/6 projetos, 0 erros, 0 avisos).
- [x] Domain continua com 141/141 testes verdes.

## Decisões tomadas

- **MediatR: NÃO** — interfaces próprias `ICommand`/`IQuery` + `ICommandHandler`/`IQueryHandler`.
- **Validação no handler** — cada handler injeta `IValidator<TCommand>` e chama `validator.ValidateAndThrowAsync(command, ct)` no início. Sem decorator/pipeline behavior.
- **Mapster** escolhido sobre AutoMapper. Uso direto via método de extensão `Adapt<T>()` (sem `MapsterMapper.IMapper`) para evitar pacote adicional.
- **DTOs de saída como records imutáveis**, sem expor `Money`/`Address` direto (sempre `MoneyDto`/`AddressDto`).
- **`PaginationRequest` com clamp 1..100** no `Take` para evitar page size abusivo.
- **Order Number** gerado como `ORD-{yyyyMMddHHmmssfff}` no handler (suficiente para MVP).
- **CreateCart idempotente** — devolve cart existente do cliente quando houver.
- **SimulatePaymentApproval** atualiza `Order.MarkAsPaid` na mesma transação (sem dispatcher de eventos).
- **Handler registry via reflexão** em `AddApplication` (sem Scrutor) — dependência zero adicional.

## Próximos passos (próxima fase)

Avançar para **Fase 4 — Infrastructure**:
1. EntityTypeConfiguration por agregado.
2. StoreDbContext completo.
3. Repositórios concretos.
4. Migration inicial.
5. Adapters de serviços externos (ViaCEP, Shipping mock, Payment mock, FileStorage local).
6. `AddInfrastructure` no DI.

## Prompt para o Claude Code

```text
Implemente a Fase 3 Application.

Antes de implementar, diga se recomenda usar MediatR neste projeto e justifique.

Crie DTOs, commands/queries, validators, interfaces e use cases principais.
Não implemente ainda os repositórios concretos nem controllers.
Ao final, rode dotnet build e atualize os checklists e 99-PROGRESSO.md.
```
