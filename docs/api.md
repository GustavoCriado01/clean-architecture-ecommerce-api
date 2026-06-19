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
- **Paginação:** queries paginadas aceitam `?page=1&pageSize=20` (lidas como `PaginationRequest`; `pageSize` clampado em `[1,100]`).
- **Rate limiting (ADR-033):** login (cliente/admin), reset/reenvio de código e recuperação de carrinho têm limite por IP. Excesso → `429` com header `Retry-After` (`code: rate_limited`). Ver [security.md](security.md).
- **Headers de segurança:** todas as respostas trazem `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy` e `Content-Security-Policy` (HSTS em produção).
- **Corpo:** limite global de 1 MB (uploads elevam para 20 MB com allowlist de tipo).
- **Erros:** [ProblemDetails RFC 7807](https://www.rfc-editor.org/rfc/rfc7807). Tipos:
  - `400 Bad Request` — `ValidationProblemDetails` com `errors{}` por propriedade.
  - `401 Unauthorized` — sem token ou inválido (login: genérico, sem revelar se o e-mail existe).
  - `403 Forbidden` — token válido, role insuficiente, ou IDOR rejeitado.
  - `404 Not Found` — agregado solicitado não existe.
  - `409 Conflict` — violação de invariante de domínio (`DomainException`/`BusinessRuleException`).
  - `429 Too Many Requests` — rate limit excedido (`Retry-After`).
  - `500 Internal Server Error` — fallback (sem stack em produção).
- **Campo `code` (ADR-044):** em alguns 409 de regra de negócio o ProblemDetails traz um `code`
  estável para o cliente reagir sem depender do texto: `confirmation_required`, `note_required`,
  `stock_conflict`, `concurrency_conflict`, `stock_large_decrease_confirmation`,
  `refund_already_pending`, `already_refunded`, `idempotency_conflict`, `idempotency_in_progress`,
  `feature_disabled` (kill switch operacional — ADR-046),
  `export_limit_exceeded` / `export_disabled` (exportação — ADR-047).

## Auth

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/auth/dev-token` | Anônimo (só Development) | Emite JWT mock para testes. Body: `{userId, email, role}`. Em produção retorna 404. |

> **RBAC (ADR-030).** Endpoints administrativos não usam mais a policy `AdminOnly`: cada um exige uma **permissão** (`[RequirePermission(...)]`) resolvida a partir da `AdminRole` do usuário. A coluna "Auth" abaixo cita a permissão exigida. `CustomerOrAdmin` + checks de ownership seguem para recursos de cliente; qualquer admin (claim `Admin`) pode atendê-los, mas leituras sensíveis (pagamentos/clientes) exigem a permissão `View*`.

## Admin Auth (equipe administrativa)

Login separado da loja. JWT carrega `Admin` (marcador) + a role específica.

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/admin/auth/login` | Anônimo | Login do admin. 401 genérico se credencial inválida, conta inativa ou inexistente. Retorna `mustChangePassword`. |
| GET | `/api/admin/auth/me` | Admin autenticado | Identidade do admin logado (sem hash). |
| POST | `/api/admin/auth/change-password` | Admin autenticado | Troca a própria senha (cobre o 1º acesso com senha temporária). Retorna sessão nova sem o flag. |

Enquanto `mustChangePassword=true`, todos os endpoints admin retornam **403 `must_change_password`** exceto `me` e `change-password`.

## Admin Users (gestão de acessos)

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/admin/users` | `ManageAdminUsers` | Lista usuários admin (status, role, criado em, último acesso). |
| POST | `/api/admin/users` | `ManageAdminUsers` | Cria usuário com 1 role. Retorna a **senha temporária** (exibida uma única vez). |
| PUT | `/api/admin/users/{id}` | `ManageAdminUsers` | Edita nome/e-mail/role. 409 se rebaixar o último Administrator ativo. |
| PATCH | `/api/admin/users/{id}/activate` | `ManageAdminUsers` | Ativa. |
| PATCH | `/api/admin/users/{id}/deactivate` | `ManageAdminUsers` | Desativa. 409 se for o último Administrator ativo. |
| POST | `/api/admin/users/{id}/reset-password` | `ManageAdminUsers` | Gera nova senha temporária (exibida uma única vez). |
| GET | `/api/admin/roles` | `ManageAdminUsers` | Lista as roles (rótulo, descrição, permissões). |

### Matriz de permissões por perfil

| Recurso | Administrator | Support | Finance | Logistics | Auditor |
|---|---|---|---|---|---|
| Dashboard | ✅ | ✅ | ✅ | ✅ | — |
| Categorias | ✅ | — | — | 👁️ | — |
| Produtos | ✅ | — | — | 👁️ | — |
| Estoque / Movimentações | ✅ | — | — | ✅ | — |
| Clientes | ✅ | ✅ | 👁️ | — | — |
| Pedidos | ✅ | 👁️ | 👁️ | ✅ (fulfillment) | — |
| Pagamentos | ✅ | 👁️ | ✅ | — | — |
| Cupons | ✅ | — | 👁️ | — | — |
| Notas Fiscais | ✅ | 👁️ | ✅ | 👁️ | — |
| Identidade / Templates / Usuários admin / Configurações | ✅ | — | — | — | — |
| **Auditoria** | **—** | — | — | — | **✅** |

> **Segregação de funções (ADR-031):** a Auditoria é exclusiva do `Auditor` — nem o `Administrator` a acessa por padrão.

## Audit Logs (trilha de auditoria)

Somente leitura, imutável. Acesso EXCLUSIVO ao `Auditor` (`ViewAuditLog`).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/admin/audit-logs` | `ViewAuditLog` | Lista paginada (mais recentes primeiro). Filtros: `adminUserId`, `action`, `entityType`, `dateFrom`, `dateTo`, `search`, `page`, `pageSize`. |
| GET | `/api/admin/audit-logs/{id}` | `ViewAuditLog` | Detalhe do evento (before/after/metadata, IP, user-agent, correlation). |
| GET | `/api/admin/access-logs` | `ViewAuditLog` | Log de **acesso/autenticação** admin (login ok/falho, inativo/bloqueado, 401/403). Filtros: `event`, `adminUserId`, `dateFrom`, `dateTo`, `search`, `page`, `pageSize`. E-mail mascarado. Ver `docs/security.md` (ADR-033). |

Ações auditadas na v1: produtos (criar/editar/preço/ativar/desativar/estoque), categorias (criar/editar/ativar/desativar), pedidos (cancelar/status/rastreio), pagamentos (reembolso/aprovação/recusa), cupons (criar/ativar/desativar), usuários admin (criar/editar/role/ativar/desativar/reset de senha), identidade visual e configurações. Não há endpoints de escrita/edição/exclusão de logs.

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
| POST | `/api/products` | AdminOnly | Cria produto (preço **> 0**; promocional **> 0** quando informado). |
| PUT | `/api/products/{id}` | AdminOnly | Atualiza nome/desc/preço (preço **> 0**). |
| PATCH | `/api/products/{id}/activate` | AdminOnly | Ativa. |
| PATCH | `/api/products/{id}/deactivate` | AdminOnly | Desativa. |
| PATCH | `/api/products/{id}/stock` | AdminOnly | Ajusta estoque (delta). Body: `{ quantity>0, adjustment, reason*, expectedCurrentStock?, confirmLargeDecrease? }`. Aceita header `Idempotency-Key`. Nunca deixa estoque negativo; saída ≥50%/que zera exige `confirmLargeDecrease=true` (`stock_large_decrease_confirmation`); `expectedCurrentStock` divergente → 409 `stock_conflict`; concorrência (`xmin`) → 409 `concurrency_conflict`. Ver ADR-044. |
| POST | `/api/products/{id}/images` | AdminOnly | Upload `multipart/form-data` (`file` + `altText?`). Otimiza p/ WebP + thumb. Retorna `ProductImageDto`. |
| GET | `/api/products/{id}/images` | Anônimo | Lista as imagens do produto. |
| PATCH | `/api/products/{id}/images/{imageId}/main` | AdminOnly | Define a imagem principal. |
| DELETE | `/api/products/{id}/images/{imageId}` | AdminOnly | Remove a imagem (do banco e do storage). |
| GET | `/api/products/{id}` | Anônimo | Detalhe (inclui `images`). |
| GET | `/api/products` | Anônimo | Lista paginada. |
| GET | `/api/products/search?q=...` | Anônimo | Busca textual. |

## Customers

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/customers` | Anônimo | Cria cliente (signup). |
| PUT | `/api/customers/{id}` | CustomerOrAdmin (owner) | Atualiza dados básicos. |
| POST | `/api/customers/{id}/addresses` | CustomerOrAdmin (owner) | Adiciona endereço. |
| PUT | `/api/customers/{id}/addresses/{addressId}` | CustomerOrAdmin (owner) | Edita endereço. |
| DELETE | `/api/customers/{id}/addresses/{addressId}` | CustomerOrAdmin (owner) | Exclui endereço (se for o principal, promove outro). |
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
| POST | `/api/carts` | CustomerOrAdmin | Cria carrinho para o cliente atual (idempotente). |
| POST | `/api/carts/sync` | CustomerOrAdmin | UNIÃO do carrinho local (anônimo) com o do backend no login. Body `{ "items": [{productId, quantity}] }`; qtd final = máximo dos dois lados. Retorna o `CartDto`. |
| PUT | `/api/carts/items` | CustomerOrAdmin | Substitui todo o carrinho do cliente (write-through logado, propaga remoções). Body `{ "items": [...] }`. Retorna o `CartDto`. |
| GET | `/api/carts/{id}` | CustomerOrAdmin (owner) | Detalhe do carrinho. |
| POST | `/api/carts/{id}/items` | CustomerOrAdmin (owner) | Adiciona item (productId, quantity). |
| PATCH | `/api/carts/{id}/items/{productId}` | CustomerOrAdmin (owner) | Atualiza quantidade. |
| DELETE | `/api/carts/{id}/items/{productId}` | CustomerOrAdmin (owner) | Remove item. |
| DELETE | `/api/carts/{id}/items` | CustomerOrAdmin (owner) | Limpa carrinho. |
| POST | `/api/carts/{id}/coupon/preview` | CustomerOrAdmin (owner) | Aplica cupom em modo "preview" (não persiste). |
| POST | `/api/carts/{id}/shipping/calculate` | CustomerOrAdmin (owner) | Calcula frete para um endereço. |
| GET | `/api/store/cart/recover?token=…` | Público (token) | Recuperação de carrinho abandonado: valida o token do e-mail, marca o clique e retorna o `CartDto` para o storefront restaurar. **Token inválido → 404; expirado → 410.** Ver `docs/abandoned-cart.md`. |

> **Desvio intencional do plano original:** `/coupon/preview` e `/shipping/calculate` ficam em `/carts/{id}` em vez de `/orders/{id}` porque os use cases operam sobre `cartId`. Cupom é aplicado de fato dentro de `CreateOrderFromCartCommand`. Documentado em [decisions.md](decisions.md).

## Wishlist (favoritos)

A wishlist pertence ao cliente autenticado (`CurrentUser.UserId`); nada é salvo
anonimamente. Toggle é idempotente e a unicidade `(CustomerId, ProductId)` é
garantida por índice único.

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/wishlist?page&pageSize` | CustomerOrAdmin | Produtos favoritados, paginados, mais recentes primeiro (`PagedResponse<ProductSummary>`). |
| GET | `/api/wishlist/ids` | CustomerOrAdmin | Apenas os ids favoritados (monta hearts/badge no front). |
| POST | `/api/wishlist/{productId}` | CustomerOrAdmin | Toggle. Retorna `{ "isFavorite": true|false }`. 404 se o produto não existir. |
| DELETE | `/api/wishlist/{productId}` | CustomerOrAdmin | Remove dos favoritos (idempotente, 204). |
| POST | `/api/wishlist/merge` | CustomerOrAdmin | UNIÃO dos favoritos locais (anônimos) com os do backend no login. Body `{ "productIds": [] }`. Retorna os ids finais. |

> As listagens de produtos (`GET /api/products`, `/api/products/search`,
> `/api/products/{id}`) passam a incluir `isFavorite` quando há cliente
> autenticado. O preenchimento é feito em lote (sem N+1).

> **Estoque (reserva):** os DTOs de produto expõem `stock` (físico),
> `reservedStock` (reservas ativas) e `availableStock` (= físico − reservadas).
> O storefront usa `availableStock`. A reserva é criada no fechamento do pedido
> (lock pessimista) e consumida no pagamento aprovado. Ver [INVENTORY.md](INVENTORY.md)
> e ADR-027. Config: `InventoryReservation__ExpirationMinutes` (default 15).

## Orders

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/orders` | CustomerOrAdmin (owner do cart) | Cria pedido a partir de um carrinho. |
| GET | `/api/orders/{id}` | CustomerOrAdmin (owner) | Detalhe. |
| PATCH | `/api/orders/{id}/status` | AdminOnly | Avança status. Fluxo NF-e: Paid → Preparing → AwaitingInvoice → InvoiceIssued → Shipped → Delivered (admin controla; Preparing pode ir direto a Shipped). |
| PATCH | `/api/orders/{id}/cancel` | CustomerOrAdmin (owner; bloqueado após Shipped) | Cancela. Body: `{ reason?, confirmationText? }`. **Admin** (ADR-044): `reason` **obrigatório** e `confirmationText` deve ser o **número do pedido** (senão 409 `confirmation_required`); cliente cancelando o próprio segue sem essas exigências. Pagamento aprovado é estornado automaticamente. |
| POST | `/api/orders/{id}/refund` | ManagePayments | Estorna + cancela o pedido. Body: `{ restockItems, reason*, confirmationText* }` — `reason` e `confirmationText` (= número do pedido) **obrigatórios** (ADR-044). Já estornado → 409 `already_refunded`; estorno em andamento → 409 `refund_already_pending`. |
| GET | `/api/orders/{id}/invoice` | CustomerOrAdmin (owner) | Nota fiscal do pedido (404 se não houver). Cliente só acessa a própria. |

> **Status de pedido (NF-e):** o enum ganhou `AwaitingInvoice` (9) e `InvoiceIssued` (10),
> entre `Preparing` e `Shipped`. As transições de nota geram timeline + e-mail ao cliente.

## Invoices (notas fiscais)

CRUD manual de notas fiscais (preparado para futura integração com emissores de NF-e).
Upload de PDF/XML para o object storage (Cloudflare R2, pasta `order-invoices/`).
1 pedido → 1 nota (índice único filtrado; exclusão é lógica).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/invoices` | AdminOnly | Busca paginada (filtros: invoiceNumber, invoiceKey, orderNumber, customer, isCancelled, dateFrom/dateTo). |
| GET | `/api/invoices/{id}` | AdminOnly | Detalhe. |
| POST | `/api/invoices` | AdminOnly | Cria (multipart: OrderId, InvoiceNumber, InvoiceKey, IsCancelled, Pdf?, Xml?). |
| PUT | `/api/invoices/{id}` | AdminOnly | Edita (multipart; pode trocar arquivos e alternar cancelamento). |
| DELETE | `/api/invoices/{id}` | AdminOnly | Exclusão lógica (204). |

## Payments

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| POST | `/api/payments` | CustomerOrAdmin (owner do order) | Cria pagamento para um pedido. |
| POST | `/api/payments/{id}/simulate-approval` | AdminOnly | Marca como aprovado; dispara `OrderPaidDomainEvent`; Order vira `Paid`. |
| POST | `/api/payments/{id}/simulate-refusal` | AdminOnly | Marca como recusado. |
| GET | `/api/payments/{id}` | CustomerOrAdmin (owner) | Detalhe. |

## Store Settings (identidade da loja)

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/store-settings` | AdminOnly | Identidade completa (nome, logo, banner, cores, contatos). |
| GET | `/api/store-settings/public` | Anônimo | Identidade pública (nome, logo, banner, cores) p/ o storefront. |
| PUT | `/api/store-settings` | AdminOnly | Atualiza campos textuais (nome, cores, contatos, site). |
| POST | `/api/store-settings/logo` | AdminOnly | Upload da logo (multipart `file`; JPEG/PNG/WebP). |
| DELETE | `/api/store-settings/logo` | AdminOnly | Remove a logo. |
| POST | `/api/store-settings/home-hero` | AdminOnly | Upload do banner da home (multipart `file`). |
| DELETE | `/api/store-settings/home-hero` | AdminOnly | Remove o banner da home. |

Logo e banner vão para o Cloudflare R2 (`store-assets/*.webp`, key fixa + URL
versionada `?v=`). Detalhes em [STORAGE.md](STORAGE.md).

## Inventory Movements (livro-razão de estoque)

CRUD não se aplica — é auditoria **imutável** (somente leitura).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/inventory-movements` | AdminOnly | Livro-razão global paginado. Filtros: `productId, sku, search, movementType, dateFrom, dateTo, orderNumber, performedByUserId`. |
| GET | `/api/products/{id}/inventory-movements` | AdminOnly | Histórico de estoque de um produto. Filtros: `movementType, dateFrom, dateTo`. |

> Movimentos são gerados automaticamente: criação de produto (InitialStock),
> ajuste manual (ManualAdjustment — **Reason obrigatório** no `PATCH /api/products/{id}/stock`),
> reserva criada/consumida/liberada/expirada, cancelamento e reembolso. Ver
> [INVENTORY-MOVEMENTS.md](INVENTORY-MOVEMENTS.md) e ADR-029.

## Privacidade / LGPD (ADR-045)

Consentimento de marketing, aceite de termos e exclusão de conta (anonimização). Ver [privacy.md](privacy.md).
O cadastro (`POST /api/auth/register`) passou a exigir `acceptedTerms: true` (Termos + Política) e aceita
`acceptsMarketing` (opt-in, default false).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/account/privacy` | CustomerOrAdmin (próprio) | Consentimentos do cliente + status da última solicitação. |
| PUT | `/api/account/privacy/marketing-consent` | CustomerOrAdmin (próprio) | Liga/desliga marketing. Body: `{ accepts }`. |
| POST | `/api/account/privacy/delete-request` | CustomerOrAdmin (próprio) | Solicita exclusão. Body: `{ confirmationPhrase }` — deve ser `EXCLUIR MINHA CONTA` (senão 409 `confirmation_required`). Retorna `{ id }`. Reabre a mesma se já houver pendente. |
| POST | `/api/account/privacy/delete-request/cancel` | CustomerOrAdmin (próprio) | Cancela a solicitação pendente. |
| GET | `/api/admin/data-privacy-requests` | ViewDataPrivacy (Admin+Auditor) | Lista paginada (filtros `status`/`type`/`dateFrom`/`dateTo`). |
| GET | `/api/admin/data-privacy-requests/{id}` | ViewDataPrivacy | Detalhe. |
| POST | `/api/admin/data-privacy-requests/{id}/approve` | ManageDataPrivacy (só Administrator) | Aprova → **anonimiza** o cliente → conclui. Body: `{ notes? }`. |
| POST | `/api/admin/data-privacy-requests/{id}/reject` | ManageDataPrivacy (só Administrator) | Rejeita. Body: `{ reason }` (**obrigatório**). |

## Feature Flags / Controles Operacionais (ADR-046)

Liga/desliga comportamentos em runtime sem deploy. Ver [feature-flags.md](feature-flags.md). Flag desligada
que bloqueia um fluxo → **409** com `code=feature_disabled` (+ `flag`). O bloco público está em
`GET /api/store-settings/public` → `operational` (apenas flags públicas).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/admin/feature-flags` | ViewFeatureFlags (Admin+Auditor) | Lista as flags (catálogo + estado). |
| GET | `/api/admin/feature-flags/{key}` | ViewFeatureFlags | Detalhe (404 se desconhecida). |
| PUT | `/api/admin/feature-flags/{key}` | ManageFeatureFlags (só Administrator) | Body `{ isEnabled, reason? }`. Crítica exige motivo; auditada. |

## Exportação de Dados (ADR-047)

CSV/XLSX de pedidos, clientes e produtos. Síncrono, com limites e auditoria. RBAC por permissão dedicada.
Pedidos exigem período. Documento (CPF/CNPJ) só para Administrator. Ver [exports.md](exports.md).

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/admin/exports/orders?format=csv\|xlsx&dateFrom&dateTo&status&customerId&orderNumber` | ExportOrders | **Período obrigatório**; máx. 10k linhas. |
| GET | `/api/admin/exports/customers?format=csv\|xlsx&search&scope&anonymized&marketing&dateFrom&dateTo` | ExportCustomers | Máx. 10k; anonimizado mascarado. |
| GET | `/api/admin/exports/products?format=csv\|xlsx&term&categoryId&isActive&scope&lowStock&lowStockThreshold` | ExportProducts | Máx. 20k. |

## Dashboard

| VERB | Path | Auth | Descrição |
|---|---|---|---|
| GET | `/api/dashboard?from&to` | AdminOnly | Payload único do dashboard executivo (KPIs, séries, top produtos/categorias/clientes, pagamentos, estoque, cupons). Toda agregação no banco. Sem `from`/`to` → últimos 30 dias. Ver [DASHBOARD.md](DASHBOARD.md) e ADR-028. |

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

## Resiliência operacional (ADR-034/035/036)

### Problemas operacionais (Admin)

| Método | Rota | Permissão |
|---|---|---|
| GET | `/api/admin/operational-issues?status&type&severity&orderId&page&pageSize` | `ViewOperationalIssues` |
| GET | `/api/admin/operational-issues/{id}` | `ViewOperationalIssues` |
| POST | `/api/admin/operational-issues/{id}/resolve` `{ "resolution": "..." }` | `ManageOperationalIssues` |
| POST | `/api/admin/operational-issues/{id}/ignore` `{ "reason": "..." }` | `ManageOperationalIssues` |
| POST | `/api/admin/operational-issues/{id}/retry` | `ManageOperationalIssues` |

Resolver/ignorar/retry geram `AdminAuditLog`. Cliente nunca acessa. `retry` reprocessa
a ação segura conforme o tipo (criar frete, estornar, cancelar frete).

### Alertas operacionais (ADR-041)

| Método | Rota | Permissão |
|---|---|---|
| GET | `/api/admin/operational-alerts?status&severity&type&source&entityType&entityId&orderId&providerName&jobName&from&to&search&page&pageSize` | `ViewOperationalAlerts` |
| GET | `/api/admin/operational-alerts/summary` → `{ openTotal, criticalOpen, warningOpen, newLast24h }` | `ViewOperationalAlerts` |
| GET | `/api/admin/operational-alerts/{id}` | `ViewOperationalAlerts` |
| POST | `/api/admin/operational-alerts/{id}/acknowledge` | `ManageOperationalAlerts` |
| POST | `/api/admin/operational-alerts/{id}/resolve` `{ "note": "..." }` (opcional) | `ManageOperationalAlerts` |
| POST | `/api/admin/operational-alerts/{id}/ignore` `{ "note": "..." }` (opcional) | `ManageOperationalAlerts` |

Leitura para Support/Finance/Logistics; ações **só Administrator** na v1. Toda ação gera
`AdminAuditLog`. Alertas são populados por job de detecção + circuito/job-failure; cliente nunca acessa.

### Reconciliação financeira / fechamento (ADR-042)

| Método | Rota | Permissão |
|---|---|---|
| POST | `/api/admin/financial-reconciliation/runs` `{ provider?, periodStart, periodEnd }` → `201 { id }` | `ManageFinancialReconciliation` |
| GET | `/api/admin/financial-reconciliation/runs?provider&status&from&to&page&pageSize` | `ViewFinancialReconciliation` |
| GET | `/api/admin/financial-reconciliation/runs/{id}` (totais do fechamento) | `ViewFinancialReconciliation` |
| GET | `/api/admin/financial-reconciliation/runs/{id}/items?divergenceType&severity&status&page&pageSize` | `ViewFinancialReconciliation` |
| GET | `/api/admin/financial-reconciliation/items/{id}` | `ViewFinancialReconciliation` |
| POST | `/api/admin/financial-reconciliation/items/{id}/review` `{ "note": "..." }` (opcional) | `ManageFinancialReconciliation` |
| POST | `/api/admin/financial-reconciliation/items/{id}/ignore` `{ "note": "..." }` (opcional) | `ManageFinancialReconciliation` |
| POST | `/api/admin/financial-reconciliation/items/{id}/resolve` `{ "note": "..." }` (opcional) | `ManageFinancialReconciliation` |

Acesso para **Administrator e Financeiro** (Auditor não acessa — segregação). Executar e
revisar geram `AdminAuditLog`. Totais separam bruto/líquido/taxa/estorno/diferença (taxa não é
divergência). Cliente nunca acessa. Distinto da reconciliação de cobrança incerta (ADR-039).

### Webhook de pagamento

`POST /api/payments/webhook` — anônimo, **desligado por padrão**
(`Resilience:PaymentWebhookEnabled=false` → 404). Corpo:
`{ provider, eventId, eventType, paymentId, externalPaymentId? }`. Idempotente por
`(provider, eventId)`; eventos de aprovação passam pelo `IPaymentApprovalService`.

## Snapshots no pedido (ADR-037)

`GET /api/orders/{id}` (`OrderDto`) passa a expor os snapshots da compra:

- `customer` — `{ name, email, phone, document?, type? }` (apenas dono/admin; **não** no rastreio público).
- `shippingAddress` — endereço + `recipientName`/`recipientPhone`.
- `items[]` — `productSku`, `productImageUrl?`, `productCategoryName?`, `originalUnitPrice`,
  `promotionalUnitPrice?`, `priceSource` (`RegularPrice`|`PromotionalPrice`), `unitPrice` (aplicado), `lineTotal`.
- `coupon?` — `{ code, type, value, description?, discountAmount }`.
- `shipping` — `{ cost, estimatedDeliveryDays?, destinationZipCode?, serviceName? }`.

Os valores são **históricos** (não refletem mudanças posteriores em produto/preço/cliente/cupom/frete).
`GET /api/.../shipping/calculate` (`ShippingQuoteDto`) também retorna `estimatedDeliveryDays`.

## Delete lógico (ADR-038)

Produto, Categoria, Cliente e Cupom usam **delete lógico** (não há exclusão física). Apenas o
**Administrador** pode remover/restaurar (permissões `Delete*`, herdadas só por ele).

| Método | Rota | Descrição |
|---|---|---|
| `DELETE` | `/api/products/{id}?reason=` | Remove (soft) o produto. `reason` opcional. |
| `POST` | `/api/products/{id}/restore` | Restaura; **409** se o SKU já estiver em uso por outro ativo. |
| `GET` | `/api/products/admin?status=&term=&categoryId=` | Listagem admin. `status`: `active`\|`inactive`\|`deleted`\|`all` (default = ativos+inativos, sem removidos). |
| `DELETE`/`POST` | `/api/categories/{id}` · `/api/categories/{id}/restore` | Soft delete (bloqueia se houver produtos ativos) / restore (409 se slug em uso). |
| `GET` | `/api/categories/admin?status=` | Listagem admin com filtro de status. |
| `DELETE`/`POST` | `/api/customers/{id}` · `/api/customers/{id}/restore` | Soft delete (bloqueia login/compra) / restore (409 se e-mail em uso). |
| `GET` | `/api/customers?status=` | `status`: `active` (default) \| `deleted`. |
| `DELETE`/`POST` | `/api/coupons/{id}` · `/api/coupons/{id}/restore` | Soft delete (não aplicável em novos pedidos) / restore (409 se code em uso). |
| `GET` | `/api/coupons?status=` | `status`: `deleted` mostra removidos; ausente = não removidos. |

Endpoints públicos/da Store **sempre** excluem removidos: detalhe de produto/categoria removido → **404**;
adicionar produto removido ao carrinho ou usar cupom removido → erro (400/409). `GET /api/carts/{id}`
retorna `items[].isAvailable=false` para itens cujo produto foi removido/inativado após entrarem no carrinho.

## Idempotência (ADR-040)

Header **`Idempotency-Key`** (opcional, recomendado) nas operações críticas:
`POST /api/orders` (checkout) e `POST /api/payments`. O frontend Store gera uma key
por **tentativa** e a reutiliza em retries (timeout/erro de rede/duplo clique).

- **1ª execução** com a key → processa e guarda a referência do recurso criado.
- **Repetição** com a mesma key → retorna o **mesmo** recurso (mesmo `OrderId`/`PaymentId`).
- **Mesma key + payload diferente** → **409** (`code: idempotency_conflict`).
- **Operação concorrente em andamento** → **409** (`code: idempotency_in_progress`).
- **Sem header** → fallback seguro: checkout dedup por carrinho+versão; pagamento dedup
  por "pagamento ativo do pedido". Conflito de concorrência no banco → **409**.

Webhooks de pagamento continuam idempotentes por `(Provider, ProviderEventId)`
(`ProcessedExternalEvent`, ADR-036) — independente do `Idempotency-Key`.
