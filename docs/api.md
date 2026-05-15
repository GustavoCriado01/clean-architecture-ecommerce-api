# API REST

**Fonte canônica:** `/swagger` (Swagger UI em Development) e `/swagger/v1/swagger.json` (OpenAPI bruto). Swagger expõe **33 paths**.

Esta doc serve como índice navegável. Para contratos JSON detalhados, consulte o Swagger.

## Convenções gerais

- **Prefixo:** todos os endpoints sob `/api/...`.
- **Auth:** JWT Bearer (HS256). Endpoints sem `[Authorize]` são anônimos.
- **Policies:**
  - `AdminOnly` — requer role `Admin`.
  - `CustomerOrAdmin` — requer role `Customer` ou `Admin`.
- **Anti-IDOR:** controllers que mutam recurso de usuário (Carts, Orders, Payments) verificam ownership antes da operação. Detalhes em [authentication.md](authentication.md).
- **Paginação:** queries paginadas aceitam `?page=1&pageSize=20` (lidas como `PaginationRequest` em Application).
- **Erros:** [ProblemDetails RFC 7807](https://www.rfc-editor.org/rfc/rfc7807). Tipos:
  - `400 Bad Request` — `ValidationProblemDetails` com `errors{}` por propriedade.
  - `401 Unauthorized` — sem token ou inválido.
  - `403 Forbidden` — token válido, role insuficiente, ou IDOR rejeitado.
  - `404 Not Found` — agregado solicitado não existe.
  - `409 Conflict` — violação de invariante de domínio (`DomainException`).
  - `500 Internal Server Error` — fallback (sem stack em produção).

## Auth

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/auth/dev-token` | Anônimo (só Development) | Emite JWT mock para testes. Body: `{userId, email, role}`. Em produção retorna 404. |

## Categories

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/categories` | AdminOnly | Cria categoria. 201 + body. |
| PUT | `/api/categories/{id}` | AdminOnly | Atualiza nome/slug. |
| PATCH | `/api/categories/{id}/activate` | AdminOnly | Ativa categoria (idempotente). |
| PATCH | `/api/categories/{id}/deactivate` | AdminOnly | Desativa (idempotente). |
| GET | `/api/categories/{slug}` | Anônimo | Busca por slug. |
| GET | `/api/categories` | Anônimo | Lista com paginação. |

## Products

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/products` | AdminOnly | Cria produto. |
| PUT | `/api/products/{id}` | AdminOnly | Atualiza nome/desc/preço. |
| PATCH | `/api/products/{id}/activate` | AdminOnly | Ativa. |
| PATCH | `/api/products/{id}/deactivate` | AdminOnly | Desativa. |
| PATCH | `/api/products/{id}/stock` | AdminOnly | Ajusta estoque (delta). |
| POST | `/api/products/{id}/images` | AdminOnly | Upload via `multipart/form-data` (`IFormFile`). |
| GET | `/api/products/{id}` | Anônimo | Detalhe. |
| GET | `/api/products` | Anônimo | Lista paginada. |
| GET | `/api/products/search?q=...` | Anônimo | Busca textual. |

## Customers

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/customers` | Anônimo | Cria cliente (signup). |
| PUT | `/api/customers/{id}` | CustomerOrAdmin (owner) | Atualiza dados básicos. |
| POST | `/api/customers/{id}/addresses` | CustomerOrAdmin (owner) | Adiciona endereço. |
| PATCH | `/api/customers/{id}/addresses/{addressId}/main` | CustomerOrAdmin (owner) | Marca endereço principal. |
| GET | `/api/customers/{id}` | CustomerOrAdmin (owner) | Detalhe. |
| GET | `/api/customers/{customerId}/orders` | CustomerOrAdmin (owner) | Lista pedidos do cliente. |

## Addresses

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/addresses/zipcode/{zipcode}` | Anônimo | Consulta CEP via `IZipCodeService` (ViaCep em prod, fake em testes). |

## Carts

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/carts` | CustomerOrAdmin | Cria carrinho para o cliente atual. |
| GET | `/api/carts/{id}` | CustomerOrAdmin (owner) | Detalhe do carrinho. |
| POST | `/api/carts/{id}/items` | CustomerOrAdmin (owner) | Adiciona item (productId, quantity). |
| PATCH | `/api/carts/{id}/items/{productId}` | CustomerOrAdmin (owner) | Atualiza quantidade. |
| DELETE | `/api/carts/{id}/items/{productId}` | CustomerOrAdmin (owner) | Remove item. |
| DELETE | `/api/carts/{id}/items` | CustomerOrAdmin (owner) | Limpa carrinho. |
| POST | `/api/carts/{id}/coupon/preview` | CustomerOrAdmin (owner) | Aplica cupom em modo "preview" (não persiste). |
| POST | `/api/carts/{id}/shipping/calculate` | CustomerOrAdmin (owner) | Calcula frete para um endereço. |

> **Desvio intencional do plano original:** `/coupon/preview` e `/shipping/calculate` ficam em `/carts/{id}` em vez de `/orders/{id}` porque os use cases operam sobre `cartId`. Cupom é aplicado de fato dentro de `CreateOrderFromCartCommand`. Documentado em [decisions.md](decisions.md).

## Orders

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/orders` | CustomerOrAdmin (owner do cart) | Cria pedido a partir de um carrinho. |
| GET | `/api/orders/{id}` | CustomerOrAdmin (owner) | Detalhe. |
| PATCH | `/api/orders/{id}/status` | AdminOnly | Avança status (Pending → Paid → Shipped → Delivered). |
| PATCH | `/api/orders/{id}/cancel` | CustomerOrAdmin (owner; bloqueado após Shipped) | Cancela. |

## Payments

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/payments` | CustomerOrAdmin (owner do order) | Cria pagamento para um pedido. |
| POST | `/api/payments/{id}/simulate-approval` | AdminOnly | Marca como aprovado; dispara `OrderPaidDomainEvent`; Order vira `Paid`. |
| POST | `/api/payments/{id}/simulate-refusal` | AdminOnly | Marca como recusado. |
| GET | `/api/payments/{id}` | CustomerOrAdmin (owner) | Detalhe. |

## Health checks

| Path | Predicado | Uso |
|---|---|---|
| `/health` | todos os checks | Status geral |
| `/health/ready` | tag `ready` | Postgres + storage (Local ou AzureBlob conforme provider) |
| `/health/live` | nenhum | Apenas confirma que o host responde |

Probes recomendadas por plataforma em [cloud-azure.md](cloud-azure.md) seção 8.

## CorrelationId

Toda request aceita/ecoa `X-Correlation-Id`. Se ausente, o middleware gera um GUID32. O header aparece sempre na resposta e nos logs estruturados (`{CorrelationId}` via Serilog `LogContext`).

## Exemplo de chamada autenticada

```bash
# 1. Pegar token (Development apenas)
TOKEN=$(curl -s -X POST http://localhost:5295/api/auth/dev-token \
  -H "Content-Type: application/json" \
  -d '{"userId":"11111111-1111-1111-1111-111111111111","email":"admin@store.com","role":"Admin"}' \
  | jq -r .accessToken)

# 2. Criar categoria
curl -X POST http://localhost:5295/api/categories \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"name":"Eletrônicos","slug":"eletronicos"}'
```

## Erros típicos

```json
// 400 — ValidationProblemDetails
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "Validation failed",
  "status": 400,
  "errors": {
    "Name": ["'Name' must not be empty."],
    "Slug": ["'Slug' must be at least 3 characters."]
  }
}

// 404 — ProblemDetails
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Not Found",
  "status": 404,
  "detail": "Category 'inexistente' não encontrado."
}

// 409 — domínio violado
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.8",
  "title": "Conflict",
  "status": 409,
  "detail": "Estoque insuficiente para o produto SKU-001."
}
```
