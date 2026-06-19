# Autenticação e Autorização

API protegida por **JWT Bearer (HS256)**. Não há provider externo — o JWT é validado localmente com chave simétrica. Em Development há um endpoint de mock (`/api/auth/dev-token`); em produção, o token deve ser emitido pelo seu próprio provedor (futuro `/api/auth/login`, hoje **não implementado**).

## Visão geral

| Item | Valor |
|---|---|
| Algoritmo | HS256 (HMAC-SHA256, chave simétrica) |
| Validação | Issuer, Audience, Lifetime, Signing Key (`ClockSkew = 0`) |
| Schema | `Bearer` |
| Header | `Authorization: Bearer <token>` |
| Expiração default | 60 minutos (`Jwt:ExpirationMinutes`) |
| Renovação | **Não há refresh token** (limitação atual) |

Configuração em `src/Store.Api/Program.cs` (seção `// ---- Auth ----`).

## Claims emitidas

O `JwtTokenService` (`src/Store.Api/Auth/JwtTokenService.cs`) produz um token com as seguintes claims:

| Claim | Tipo | Conteúdo |
|---|---|---|
| `sub` (`JwtRegisteredClaimNames.Sub`) | string | `userId` (Guid) |
| `nameidentifier` (`ClaimTypes.NameIdentifier`) | string | `userId` (Guid) — usado por `HttpCurrentUserService.UserId` |
| `email` (`ClaimTypes.Email`) | string | e-mail do usuário |
| `role` (`ClaimTypes.Role`) | string | `Admin` ou `Customer` |
| `jti` | string | GUID por token (anti-replay rudimentar) |
| `iss` / `aud` / `nbf` / `exp` | padrão JWT | preenchidos a partir de `JwtSettings` |

> O `sub` e o `nameidentifier` recebem o mesmo valor para compatibilidade: `JwtBearer` mapeia `sub` para `nameidentifier` em alguns paths e algumas bibliotecas leem direto de `sub`. Manter os dois evita armadilhas.

## Perfis (roles)

São aceitos exatamente dois valores:

- **`Admin`** — pode operar qualquer recurso (administração geral, gestão de catálogo, troca de status de pedidos/pagamentos).
- **`Customer`** — só pode operar **os próprios recursos** (próprio carrinho, próprios pedidos, próprios pagamentos, próprios dados de cliente).

O `DevAuthController` rejeita qualquer outro valor com 400.

## Policies

Configuradas em `Program.cs`:

```csharp
options.AddPolicy("AdminOnly",
    p => p.RequireAuthenticatedUser().RequireRole("Admin"));

options.AddPolicy("CustomerOrAdmin",
    p => p.RequireAuthenticatedUser().RequireRole("Customer", "Admin"));
```

Uso por endpoint:

| Endpoint | Policy |
|---|---|
| `POST /api/categories`, `PUT /api/categories/{id}`, `PATCH /api/categories/{id}/activate\|deactivate` | `AdminOnly` |
| `GET /api/categories[...]`, `GET /api/categories/{slug}` | Anônimo |
| `POST /api/products`, `PUT /api/products/{id}`, `PATCH /api/products/{id}/...`, `POST /api/products/{id}/images` | `AdminOnly` |
| `GET /api/products[...]` | Anônimo |
| `POST /api/customers` (signup) | Anônimo |
| `GET\|PUT /api/customers/{id}`, addresses | `CustomerOrAdmin` + ownership check |
| `GET /api/customers/{customerId}/orders` | `CustomerOrAdmin` + ownership check |
| `GET /api/addresses/zipcode/{zipcode}` | Anônimo |
| `POST /api/carts`, `GET\|POST\|PATCH\|DELETE /api/carts/{id}/...` | `CustomerOrAdmin` + ownership check |
| `POST /api/orders`, `GET /api/orders/{id}`, `PATCH /api/orders/{id}/cancel` | `CustomerOrAdmin` + ownership check |
| `PATCH /api/orders/{id}/status` | `AdminOnly` |
| `POST /api/payments`, `GET /api/payments/{id}` | `CustomerOrAdmin` + ownership check |
| `POST /api/payments/{id}/simulate-approval\|refusal` | `AdminOnly` |
| `POST /api/auth/dev-token` | Anônimo, **só em Development** |
| `/health`, `/health/ready`, `/health/live`, `/swagger` | Anônimo |

Listagem completa (verbos + auth) em [api.md](api.md).

## Proteção contra IDOR

Policies sozinhas não bastam: um `Customer` autenticado **não pode** acessar o carrinho/pedido/pagamento de outro `Customer`. Por isso os controllers que mutam ou expõem recurso de usuário fazem um **check de ownership** explícito antes da operação. Padrão usado:

```csharp
// src/Store.Api/Controllers/OrdersController.cs (resumido)
if (!User.IsInRole("Admin"))
{
    var cart = await getCartHandler.HandleAsync(new GetCartQuery(command.CartId), ct);
    if (_currentUser.UserId != cart.CustomerId) return Forbid();
}
```

- **Admin bypassa** o check (acesso administrativo).
- Quando o recurso não existe → segue o fluxo normal, que cai em `NotFoundException` → 404.
- Quando o recurso existe mas pertence a outro cliente → `403 Forbidden`.

Controllers que aplicam o padrão hoje:

- `CartsController` (anti-IDOR em `GET`, `POST items`, `PATCH items`, `DELETE items`, `coupon/preview`, `shipping/calculate`).
- `OrdersController` (criação a partir do cart do dono; consulta/cancel do pedido do dono; troca de status só por Admin).
- `PaymentsController` (criação para order do dono; consulta do payment do dono; aprovação/recusa só por Admin).
- `CustomersController` (`GET`/`PUT` do próprio cliente; `addresses`; `orders`).

`ICurrentUserService` (`src/Store.Application/Abstractions/Services/ICurrentUserService.cs`) expõe `UserId` (lido de `NameIdentifier`), `UserEmail` e `IsAuthenticated`. Implementação HTTP em `src/Store.Api/Auth/HttpCurrentUserService.cs`.

## `DevAuthController` (mock para Development)

Endpoint anônimo `POST /api/auth/dev-token` retorna um JWT válido para testes manuais (Swagger, curl, Postman). **Em qualquer ambiente diferente de `Development` retorna 404.**

```bash
curl -X POST http://localhost:5295/api/auth/dev-token \
  -H "Content-Type: application/json" \
  -d '{"customerId":"11111111-1111-1111-1111-111111111111","email":"admin@store.com","role":"Admin"}'
```

Resposta:

```json
{
  "token": "eyJhbGciOi...",
  "expiresAt": "2026-05-14T19:00:00Z",
  "customerId": "11111111-1111-1111-1111-111111111111",
  "role": "Admin"
}
```

Regras:

- `role` aceita `Admin` ou `Customer` (case-insensitive). Outros valores → 400.
- `customerId` `Guid.Empty` ou omitido → gera novo Guid.
- `email` é apenas informativo (não há base de usuários).

## Swagger + Bearer

`AddSwaggerGen` em `Program.cs` registra o esquema `Bearer` para o Swagger UI:

```csharp
options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
{
    Name = "Authorization",
    In = ParameterLocation.Header,
    Type = SecuritySchemeType.Http,
    Scheme = "Bearer",
    BearerFormat = "JWT",
    Description = "Cole apenas o token (sem o prefixo 'Bearer ')."
});
```

Como autenticar no Swagger:

1. Subir a API em Development (Swagger habilitado).
2. Em `POST /api/auth/dev-token`, executar com o role desejado.
3. Copiar o `token` da resposta.
4. Clicar em **Authorize** (canto superior direito do Swagger).
5. Colar **apenas** o JWT (sem `Bearer ` na frente).
6. Cada endpoint protegido passa a aparecer com cadeado fechado e envia o header automaticamente.

## Variáveis de ambiente

| Variável | Obrigatória | Default | Descrição |
|---|---|---|---|
| `Jwt__Key` | sim em prod | vazio | Segredo HS256. **Mínimo 32 bytes**, ideal 64. Se vazio, a API sobe mas usa uma chave zerada de 64 bytes que **invalida qualquer token externo** (failure-safe). |
| `Jwt__Issuer` | sim | vazio | Valor de `iss`. Padrão usado nos testes: `Store.Api`. |
| `Jwt__Audience` | sim | vazio | Valor de `aud`. Padrão usado nos testes: `Store.Clients`. |
| `Jwt__ExpirationMinutes` | não | 60 | Tempo de vida do token. Mínimo 1 minuto. |

Origem das variáveis (Azure):

- **`Jwt__Key`** → Key Vault (ver [cloud-azure.md](cloud-azure.md) seção 6).
- **`Jwt__Issuer` / `Jwt__Audience` / `Jwt__ExpirationMinutes`** → App Settings.

Em testes de integração, `CustomWebApplicationFactory` injeta uma chave determinística de 64 bytes (`tests/Store.IntegrationTests/Infrastructure/CustomWebApplicationFactory.cs`) — ver [testing.md](testing.md).

## Como funciona uma request autenticada

```
HTTP request
   │  Authorization: Bearer eyJ...
   ▼
JwtBearer middleware
   │  - valida assinatura HS256 com Jwt__Key
   │  - valida iss/aud/exp/nbf (ClockSkew=0)
   │  - popula HttpContext.User com claims
   ▼
Authorization middleware
   │  - aplica policy (AdminOnly / CustomerOrAdmin)
   │  - 401 se não autenticado; 403 se role insuficiente
   ▼
Controller
   │  - opcionalmente: ownership check via ICurrentUserService
   │  - delega ao handler
   ▼
Handler / Domain
```

`401 vs 403`:

- **401 Unauthorized** — sem token, token inválido (assinatura/iss/aud/expirado).
- **403 Forbidden** — token válido, mas role insuficiente OU IDOR rejeitado.

## Limitações atuais

1. **Sem `/api/auth/login` real.** A API valida JWTs mas **não emite** tokens em produção. Em uso real é preciso plugar um provider (próprio ou externo: Azure AD, Auth0, IdentityServer, etc.) que emita JWTs assinados com a mesma chave/algoritmo.
2. **Sem refresh token.** Token expira → cliente precisa autenticar de novo.
3. **Sem revogação por `jti`.** Embora o `jti` esteja na claim, não há blacklist server-side.
4. **Sem 2FA / MFA.**
5. **Sem password reset / email verification.** Não há base de usuários neste backend — `customer` é só o cadastro de cliente (sem senha).
6. **Roles fixos** (`Admin`/`Customer`) — não é um modelo de permissões granulares.

## Próximos passos opcionais

- Emitir tokens a partir de um provider real (`/api/auth/login` validando hash de senha + lockout).
- Adicionar refresh tokens persistidos (DB) com rotação e revogação.
- Aceitar JWTs assinados via **JWKS** (chaves rotativas, RS256/ES256) — sai do HS256 quando houver provider externo.
- Integrar com Azure AD / Entra ID / IdentityServer.
- Adicionar policies adicionais (ex.: `StaffOnly`, `RequireConfirmedEmail`).
- Auditoria de login (timestamps, IP, user-agent) — separada de telemetria de Application Insights.
- 2FA / MFA via app autenticador.

Decisões relacionadas em [decisions.md](decisions.md).

## Política de confirmação de e-mail (HOTFIX 2026-06-02)

A confirmação de e-mail **não bloqueia mais o login**. O objetivo é deixar o
usuário entrar, ver o estado e confirmar — antes o login retornava 403 e não
havia fluxo claro para usar o código.

Regras (fonte: `Customer` no domínio):

| Situação | Login | Compra (checkout) |
|---|---|---|
| Confirmado | ✅ | ✅ |
| Não confirmado, cadastro ≤ 30 dias | ✅ | ✅ |
| Não confirmado, cadastro > 30 dias | ✅ | ❌ bloqueada |

- Campos: `Customer.CreatedAt`, `Customer.EmailConfirmedAt`, `Customer.EmailConfirmationSentAt`.
- Janela: `Customer.EmailConfirmationGracePeriod = 30 dias`; `IsPurchaseBlocked(now)`.
- Estado exposto em login/confirm/`/me` (`AuthSessionResponse`/`AuthenticatedUserDto`):
  `emailConfirmed` e `purchaseBlocked` — usados pelo frontend para banner e bloqueio.
- Checkout bloqueado ⇒ **403** com `code: "purchase_blocked"`.
- Reenvio de código (`POST /api/auth/resend-confirmation-code`): cooldown de
  **2 minutos** (`EmailConfirmationResendCooldown`). Dentro da janela ⇒ **429**
  com `code: "resend_cooldown"` e `retryAfterSeconds`.

### Validação manual da regra dos 30 dias (2026-06-03)

Cenário executado contra o ambiente local (API 8080), usuário real
`gustavoliracriado30@gmail.com`:

1. **Preparação dos dados** (SQL no Postgres):
   `UPDATE "Customers" SET "CreatedAt" = now() - interval '31 days', "EmailConfirmedAt" = NULL WHERE "Email" = '...'`
   — cadastro com mais de 30 dias e **não confirmado**.
2. **Login** (`POST /api/auth/login`) → **200**, com `emailConfirmed=false` e
   **`purchaseBlocked=true`**.
3. **Tentativa de checkout** (`POST /api/orders` com carrinho + endereço) →
   **403** com `code: "purchase_blocked"` e a mensagem
   *"Seu cadastro está pendente de confirmação há mais de 30 dias. Confirme seu
   e-mail para continuar realizando compras."*

**Resultado:** regra validada — login liberado, compra bloqueada. Para reverter,
basta confirmar o e-mail (o bloqueio some) ou ajustar o `CreatedAt`.

### Endpoints de endereço do cliente

| Método | Rota | Quem |
|---|---|---|
| `POST` | `/api/customers/{id}/addresses` | dono ou admin |
| `PUT` | `/api/customers/{id}/addresses/{addressId}` | dono ou admin |
| `DELETE` | `/api/customers/{id}/addresses/{addressId}` | dono ou admin |
| `PATCH` | `/api/customers/{id}/addresses/{addressId}/main` | dono ou admin |

Excluir o endereço **principal** promove automaticamente outro endereço a
principal (se houver). Editar não altera o principal.

## Telefone: celular obrigatório (HOTFIX 2026-06-03)

Todo telefone **de cliente** passou a ser exclusivamente **celular brasileiro**,
no formato `(00) 00000-0000` (11 dígitos: DDD + 9 + 8). Regras:

- **Exibição** com máscara; **persistência** apenas dos dígitos (`11999999999`).
- **Validação**: 11 dígitos, DDD não inicia em `0`, nono dígito `9`.
  Telefone fixo (10 dígitos) e DDI (`+55…`) são **rejeitados**.
- Backend: `Customer.SetPhone` (`PhoneRegex = ^[1-9][0-9]9[0-9]{8}$`) +
  validators de `Register`/`CreateCustomer`/`UpdateCustomer`.
- Frontend: helpers `maskMobilePhone()`, `unmaskPhone()`, `isValidMobilePhone()`
  em `lib/masks.ts` (storefront e admin); schemas Zod de cadastro, checkout e perfil.
- Exceção: o **telefone de suporte da loja** (Admin → Configurações) permanece
  com validação flexível (aceita fixo/0800), pois é um contato comercial.

## Fluxo de confirmação de e-mail (HOTFIX 2026-06-03)

Centralizamos as ações em **um único hook** — `useEmailConfirmationActions()`
(storefront) — usado por todos os pontos, evitando lógica duplicada:

- **Banner global**, **bloqueio do checkout (>30 dias)** e **card do perfil**
  usam o mesmo `confirmEmail()` / `resendCode()`.
- Todo botão **"Confirmar e-mail"** dispara o reenvio do código, mostra toast e
  **redireciona para `/verify-email?email=<email>`**.
- **Perfil**: quando `emailConfirmed = false`, exibe um card "Confirme seu
  e-mail" com **[Confirmar agora]** (vai para `/verify-email?email=`) e
  **[Reenviar código]** (dispara código + toast + redireciona).
- **`/verify-email`** aceita o e-mail por querystring (`?email=`), mantém o campo
  editável, foca no código e, ao confirmar, atualiza a sessão/`/me` (o banner
  some, o checkout libera e o card desaparece).
- Estado de `EmailConfirmed` é lido por todos via `useEmailConfirmationStatus()`
  (prefere `/auth/me`, cai no snapshot da sessão).

## RBAC administrativo (ADR-030, 2026-06-07)

> Atualiza as seções acima: o login real **existe** (`/api/auth/login` para clientes;
> `/api/admin/auth/login` para a equipe). A identidade administrativa agora é
> **separada** da de clientes.

### Identidades separadas

- **`Customer`** (tabela `Customers`) — clientes da loja. Login em `/api/auth/login`.
  Cadastro público só cria `Customer`; **não há** caminho público para criar admin.
- **`AdminUser`** (tabela `AdminUsers`) — equipe administrativa. Login exclusivo em
  `/api/admin/auth/login`. Cada admin tem **exatamente uma** `AdminRole`
  (`Administrator`, `Support`, `Finance`, `Logistics`), `IsActive`, `LastLoginAt`,
  `MustChangePassword`.

### Claims do JWT admin

| Claim | Conteúdo |
|---|---|
| `role` (×2) | `Admin` (marcador de staff, compat com `CustomerOrAdmin`/`IsInRole("Admin")`) **e** a role específica (ex.: `Administrator`, `Auditor`) — esta dirige as permissões |
| `name` | nome do admin — snapshot do ator na trilha de auditoria (ADR-031) |
| `mcp` | `true` quando há senha temporária pendente de troca |
| `sub`/`nameidentifier`/`email`/`jti` | como nos tokens de cliente |

### Roles

`Administrator`, `Support`, `Finance`, `Logistics` e **`Auditor`** (ADR-031). O
`Auditor` tem **apenas** `ViewAuditLog` (trilha de auditoria, somente leitura). Por
segregação de funções, **`Administrator` recebe todas as permissões EXCETO
`ViewAuditLog`** — nem o super-admin acessa a auditoria por padrão.

### Autorização por permissão

- Enum `Permission` + mapa `RolePermissions` (`Store.Application/Admin/Authorization`)
  são a **fonte única**. `Administrator` recebe todas **exceto** `ViewAuditLog`.
- Endpoints exigem `[RequirePermission(Permission.X)]` (substitui `AdminOnly`).
  Um `PermissionPolicyProvider` materializa policies `perm:X` sob demanda; o
  `PermissionAuthorizationHandler` lê a role do token e checa o mapa.
- Endpoints dual-use (cliente/admin) mantêm ownership; o bypass de staff em
  **pagamentos** e **clientes** é `User.HasPermission(View*)` — Logística não lê
  esses recursos de terceiros.

### Senha temporária / 1º acesso

- Criação e reset de admin geram uma **senha forte temporária** exibida **uma
  única vez**. `MustChangePassword=true` até o admin trocar em
  `/api/admin/auth/change-password`.
- Enquanto pendente, `MustChangePasswordActionFilter` bloqueia todos os endpoints
  admin (403 `must_change_password`) exceto `me` e `change-password`.

### Regras de segurança

- Não é possível **desativar** nem **rebaixar** o último `Administrator` ativo (409).
- **Usuário inativo não loga** (401 genérico — não vaza o estado da conta).
- Nenhum endpoint retorna `PasswordHash`.
- Apenas `Administrator` (`ManageAdminUsers`) cria/edita/ativa/reseta admins.
- O frontend esconde menu/rotas/botões por permissão, mas o **backend é a fonte
  final**. Ver [security.md](security.md) e [decisions.md](decisions.md) ADR-030.

## Proteção de login (ADR-033)

- **Rate limit por IP** em login de cliente e admin (e em reset/reenvio de código):
  excesso retorna `429` com `Retry-After`. Mensagens genéricas no front.
- **Lockout de brute-force só para `AdminUser`** (5 falhas/15 min → bloqueio 15 min);
  resposta segue 401 genérico (não revela o bloqueio). Cliente fica só com rate limit
  (evita DoS de bloqueio de conta).
- **Anti-timing**: hash fictício quando o e-mail não existe (mitiga enumeração por tempo).
- **Log de acesso admin** (`AdminAccessLog`): login ok/falho, inativo/bloqueado e 401/403
  em `/api/admin/*`, com e-mail mascarado. Detalhes em [security.md](security.md).
- **Token no cliente**: JWT em `localStorage` (sem cookies de auth) — CSRF não se aplica.
