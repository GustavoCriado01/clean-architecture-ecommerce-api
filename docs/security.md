# Segurança

Resumo das decisões e mecanismos de segurança do projeto. Foco no controle de
acesso administrativo (RBAC) introduzido no ADR-030. Complementa
[authentication.md](authentication.md).

## Modelo de acesso

- **Clientes da loja** (`Customer`) e **equipe administrativa** (`AdminUser`) são
  identidades **separadas**, em tabelas e fluxos de login distintos. A tela
  pública nunca cria nem autentica administradores.
- **RBAC básico**: cada admin tem **uma** `AdminRole`
  (`Administrator`, `Support`, `Finance`, `Logistics`). A autorização é por
  **permissões** derivadas da role (mapa `RolePermissions`, fonte única no backend).

## Princípios

1. **Backend é a fonte final.** O frontend esconde menu/rotas/botões por
   conveniência (UX), mas toda ação protegida é validada no servidor via
   `[RequirePermission(...)]` + checks de ownership. Esconder botão **não** é
   controle de acesso.
2. **Menos privilégio.** Cada perfil recebe só o necessário (ver matriz em
   [api.md](api.md)). `Administrator` é o único com gestão de usuários,
   configurações, identidade visual e templates.
3. **Falha fechada.** Token sem a role específica → sem permissões admin.
   Chave JWT ausente → chave zerada que invalida qualquer token (failure-safe).

## Garantias do controle de acesso

| Regra | Onde é aplicada |
|---|---|
| Cliente comum não acessa `/api/admin/*` | policies de permissão (403) |
| Usuário inativo não loga | `AdminLoginCommand` (401 genérico) |
| Conta desativada após emissão do token não opera | `GetAdminMeQuery` / re-validação |
| Não ficar sem `Administrator` ativo | `UpdateAdminUser` / `SetAdminUserActive` (409) |
| Só `Administrator` gerencia admins | `ManageAdminUsers` nos endpoints |
| Senha temporária exige troca no 1º acesso | `MustChangePasswordActionFilter` + `mcp` claim |
| Nunca retornar senha/hash | DTOs não expõem `PasswordHash` |
| Admin não criado pela loja | cadastro público só cria `Customer` |

## Senhas

- Hash **PBKDF2** (`Pbkdf2PasswordHasher`); nunca persistimos/retornamos plaintext.
- Senha temporária de admin: forte (16 chars, 4 classes), exibida **uma vez**.
- Troca de senha exige a senha atual + política forte (igual ao cadastro).
- Reset de senha de cliente: token de uso único com expiração; resposta neutra
  em `forgot-password` (anti-enumeração).

## Privacidade / anti-enumeração

- Login (cliente e admin) retorna **401 genérico** — não revela se o e-mail existe
  ou se a conta está inativa.
- `forgot-password` responde sempre com mensagem neutra.

## Defesa contra IDOR

- Recursos de cliente (carrinho, pedido, pagamento, perfil) checam ownership.
  Admin bypassa conforme a permissão: pagamentos/clientes exigem `View*`
  (Logística não acessa recursos de terceiros). Ver [authentication.md](authentication.md).

## Trilha de auditoria administrativa (ADR-031)

Toda ação administrativa relevante (criar/editar/preço de produto, ajustar estoque,
cancelar pedido, mudar status/rastreio, reembolsar/aprovar/recusar pagamento,
CRUD de cupom, CRUD/role/status de usuário admin, identidade visual e
configurações) é registrada em **`AdminAuditLog`** — uma trilha **imutável**
(append-only; sem update/delete) com snapshots do ator e do recurso.

| Garantia | Como |
|---|---|
| Imutável | Repositório só `Add` + leitura; sem endpoints de escrita; correção gera novo evento |
| Transacional | `IAdminAuditLogger` apenas encena o log; o handler comita no mesmo `SaveChanges` |
| Sem dado sensível | Sanitizador redige `pass/hash/token/secret/cvv/pan/…`; nunca grava senha/cartão |
| Só ações de admin | `IAdminAuditLogger` é no-op quando o ator não é admin (cliente/Worker) |
| Acesso restrito | `GET /api/admin/audit-logs[/{id}]` exige `ViewAuditLog` (somente `Auditor`) |

**Segregação de funções:** a role **`Auditor`** tem **apenas** `ViewAuditLog` —
nenhuma ação operacional. E o **`Administrator` NÃO** acessa a auditoria por
padrão (`Administrator` = todas as permissões **exceto** `ViewAuditLog`). Quem
audita não opera; quem opera não controla a trilha.

> Distinto do `InventoryMovement` (livro-razão de estoque): este registra a AÇÃO
> de negócio do admin; aquele registra a MOVIMENTAÇÃO física. Ver ADR-031.

## RBAC da Central de Alertas (ADR-041)

A Central de Alertas Operacionais usa duas permissões:

| Permissão | Roles | O quê |
|---|---|---|
| `ViewOperationalAlerts` | `Administrator`, `Support`, `Finance`, `Logistics` (**não** `Auditor`) | Listar/ver alertas e o resumo |
| `ManageOperationalAlerts` | **só `Administrator`** (v1) | Acknowledge / resolve / ignore |

Manage por domínio (ex.: Logística agir só em alertas de frete) é evolução futura.
`Auditor` permanece segregado (apenas `ViewAuditLog`). Toda ação de gerenciamento de
alerta é registrada em `AdminAuditLog` (`OperationalAlertAcknowledged/Resolved/Ignored`).

## RBAC da Reconciliação Financeira (ADR-042)

| Permissão | Roles | O quê |
|---|---|---|
| `ViewFinancialReconciliation` | `Administrator`, `Finance` | Listar execuções, totais e divergências |
| `ManageFinancialReconciliation` | `Administrator`, `Finance` | Executar reconciliação; revisar/ignorar/resolver divergências |

**Auditor NÃO tem acesso** à reconciliação financeira (decisão da v1): dados sensíveis de
pagamento/taxa/estorno/valores ficam fora do escopo do Auditor, que permanece restrito à
trilha de auditoria. Support/Logistics também não acessam. Execução manual e revisão geram
`AdminAuditLog` (`FinancialReconciliationExecuted`, `FinancialReconciliationItemReviewed/Ignored/Resolved`).

## Job diário de consistência (ADR-043)

Sem endpoint nem novo acesso na v1 — é apenas job agendado (Worker). Os logs usam `runId`/
`correlationId` e **não** expõem dados sensíveis (sanitização já aplicada ao projeto). Issues/
alertas gerados pelo job ficam visíveis na Central de Alertas (`Source="ConsistencyCheck"`),
sujeita ao RBAC já existente. Execução manual via Admin (com `AdminAuditLog`) é evolução futura.

## Hardening de segurança (ADR-033)

### Rate limiting
Limiter nativo do ASP.NET Core, políticas de **janela fixa por IP** (seção `RateLimiting`,
desligável por `Enabled=false`):

| Política | Endpoint | Default |
|---|---|---|
| `customer-login` | `POST /api/auth/login` | 5 / 15 min |
| `admin-login` | `POST /api/admin/auth/login` | 5 / 15 min |
| `password-reset` | `forgot-password` / `reset-password` | 5 / 15 min |
| `email-resend` | `resend-confirmation-code` | 5 / 15 min |
| `cart-recover` | `GET /api/store/cart/recover` | 20 / 15 min |
| global (anônimo) | todo o tráfego | 300 / min |

Rejeição → **429 `application/problem+json`** (`code: rate_limited`) com header `Retry-After`.
Atrás de proxy, depende de `ForwardedHeaders` (opt-in) para não agrupar tudo sob o IP do proxy.

### Brute-force / lockout (admin)
`AdminUser` conta falhas na janela (`AdminLockout`: `MaxFailedAttempts`/`WindowMinutes`/`LockoutMinutes`,
default 5/15/15). Ao estourar, a conta fica **bloqueada temporariamente**; a resposta segue
**401 genérico** (não revela o lockout). **Cliente não tem lockout** — só rate limit — para evitar
**DoS de bloqueio de conta** por tentativas em massa. **Anti-timing**: `IPasswordHasher.VerifyDummy`
executa uma PBKDF2 de custo equivalente quando o e-mail não existe (mitiga enumeração por tempo).
MFA/2FA e captcha ficam como evolução futura.

### Log de acesso administrativo (`AdminAccessLog`)
Trilha **separada** da auditoria de negócio (login falho não tem ator e gera volume). Append-only.
Registra: `LoginSucceeded`, `LoginFailed`, `LoginBlockedInactive`, `LoginLockedOut`, `AccessDenied` (403)
e `Unauthenticated` (401) — estes dois via `IAuthorizationMiddlewareResultHandler` nas rotas
`/api/admin/*` (exceto `/api/admin/auth/*`). E-mail **mascarado** (`a***@dom`), motivo **genérico**,
IP/UA/path/correlation. Leitura: `GET /api/admin/access-logs` reusando a permissão **`ViewAuditLog`**
(somente Auditor nesta v1; granularidade própria = evolução futura).

### CSRF
A autenticação usa **somente Bearer token em header**, **sem cookies** de sessão e **sem refresh token
em cookie**. CSRF explora credenciais enviadas automaticamente pelo navegador (cookies) — um header
`Authorization` não é. **Logo, não há vetor de CSRF** e **não** adicionamos anti-forgery artificial.
Se um dia o refresh token migrar para cookie, aplicar `HttpOnly` + `Secure` + `SameSite=Strict` +
anti-forgery token.

### XSS
Front (storefront e admin) **não usa `dangerouslySetInnerHTML`** — todo conteúdo vindo do backend
(produto, cupom, cliente, endereço, identidade visual) passa pelo escaping padrão do React. Backend
escapa HTML dinâmico de e-mails (`HtmlEmailComposer`/`OrderEmailHtml`/`CartEmailHtml`) e saneia
cores/URLs de branding. O **JWT fica em `localStorage`** — aceitável dada a ausência de sinks de XSS;
um cookie `HttpOnly` exigiria infra de refresh token (fora de escopo). A CSP conservadora é defesa
em profundidade.

### Headers de segurança
`SecurityHeadersMiddleware` (seção `Security`): `X-Content-Type-Options: nosniff`,
`X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy` e **CSP** `default-src 'none';
frame-ancestors 'none'; base-uri 'none'; form-action 'none'` (isenta no Swagger). **HSTS** só em
produção (`Security:Hsts=true`). A CSP é conservadora de propósito (a API serve JSON); evoluções
mais finas ficam documentadas como futuro.

### Limites de input
Corpo **global de 1 MB** (`RequestLimits:MaxBodyBytes`, Kestrel); uploads elevam para 20 MB via
`[RequestSizeLimit]` e validam **content-type allowlist** (imagens: jpeg/png/webp; NF-e: pdf/xml),
tamanho e nome — imagens são reprocessadas (`IImageProcessor`). Paginação clampada em `[1,100]`.
Validação final é sempre no backend (FluentValidation); o front (Zod) é só UX.

### CORS
Sem `AllowAnyOrigin`; origens vêm de `Cors:AllowedOrigins` por ambiente (prod deve preencher;
vazio = nenhuma origem cross-site liberada). Sem credentials inseguro (auth é por header).

### Hangfire Dashboard
Exposto **apenas pelo Worker** (`/hangfire`). Em Dev: anônimo. Em produção: **Basic-Auth**
(`Hangfire__Dashboard__Username/Password`); sem credenciais → bloqueia (falha-fechada).
**Recomendação de produção:** desabilitar o dashboard quando não for necessário, ou protegê-lo por
VPN/IP-allowlist/reverse proxy — **nunca público**.

### Erros e secrets
Erros via `ProblemDetails`; **stack trace só em Development**; 500 genérico em prod. Mensagens de auth
genéricas. Secrets (JWT key, Resend API key, R2) **por env/user-secrets**, nunca versionados; DTOs não
expõem `PasswordHash`; a chave Resend nunca é logada. Cofre de secrets gerenciado = evolução futura.

## Fora de escopo (não bloqueado pela arquitetura)

Múltiplas roles por usuário, permissões customizadas por usuário, ABAC, MFA/2FA,
SSO/Azure AD, auditoria de login (IP/user-agent), revogação por `jti`,
exportação CSV/Excel da trilha, assinatura criptográfica/WORM, integração SIEM,
retenção automática de logs. A modelagem (enum de role, mapa de permissões,
identidade separada, trilha imutável) permite evoluir para esses itens sem
reescrever os endpoints.

## Delete lógico ≠ anonimização LGPD (ADR-038)

O delete lógico de **cliente** (`IsDeleted`) é um **bloqueio operacional**, não anonimização:
- **Bloqueia** login, criação de carrinho e checkout do cliente removido; oculta-o das listagens comuns
  (visível ao Admin sob filtro `status=deleted`, para suporte/histórico).
- **Preserva** os dados pessoais e os pedidos antigos (com snapshots — ADR-037), por necessidade
  operacional, fiscal e financeira.
- Apenas o **Administrador** remove/restaura (permissão `DeleteCustomers`); cada ação é auditada
  (`CustomerSoftDeleted`/`CustomerRestored`).

**Anonimização completa / direito ao esquecimento** (apagar ou pseudonimizar PII, mantendo o pedido
financeiramente íntegro) é **evolução futura** — não implementada nesta versão. Não exponha dados de
cliente removido em fluxos públicos; o acesso administrativo permanece conforme a permissão.

## Proteção contra erro humano em ações sensíveis (ADR-044)

Confirmações reforçadas e validações fortes reduzem **erro operacional** sem abrir brecha de segurança:

- **Backend é a fonte final.** Motivo, confirmação (digitar o número do pedido), limites de estoque,
  preço/cupom e nota em alerta crítico são validados no servidor. O modal do Admin é apenas UX — **não
  há bypass via API** (chamada direta sem `confirmationText`/`reason` correto recebe 409, não executa).
- **RBAC inalterado.** As mesmas permissões continuam guardando os endpoints (`ManageInventory`,
  `ManagePayments`, etc.); a proteção contra erro humano é adicional, não substitui a autorização.
- **Trilha + idempotência.** Toda ação crítica gera `AdminAuditLog`; cancelamento/estorno (máquina de
  estados) e ajuste de estoque (`Idempotency-Key`) não duplicam efeito em duplo clique/retry.
- **Sem vazamento.** Mensagens de erro usam ProblemDetails com `code` estável e texto amigável; nada de
  stack trace em produção (`GlobalExceptionHandler`).
- **Concorrência.** `xmin` em `Product` impede gravar ajuste sobre saldo defasado (lost update → 409).

**Fora desta versão (arquitetura preparada):** maker-checker / aprovação em duas pessoas, 2FA para
ação crítica, permissão granular por ação, captcha, assinatura digital. Ver ADR-044 em `decisions.md`.

## Privacidade / LGPD (ADR-045)

- **Isolamento por usuário.** Endpoints de privacidade do cliente usam o usuário do token; cada cliente
  só acessa a própria solicitação (IDOR rejeitado). Endpoints administrativos atrás de RBAC
  (`ViewDataPrivacy`/`ManageDataPrivacy`).
- **Anonimização transacional e idempotente** (`ICustomerAnonymizationService`): mascarra PII, **invalida
  senha e tokens** (reset/confirmação), revoga marketing, remove endereços/carrinho/wishlist e encerra a
  recuperação de carrinho. Rodar duas vezes não quebra nada.
- **Bloqueio de login derivado** (`CanLogin = !IsAnonymized && !IsDeleted`); login mantém **401 genérico**
  (anti-enumeração). JWT já emitidos expiram naturalmente (sem denylist na v1 — limitação documentada).
- **Sem vazamento de PII** em logs/erros/`MetadataJson`; auditoria usa `CustomerId` + snapshots mínimos.
- **E-mail anonimizado** é único por id (`deleted-customer-{id}@anonymous.local`) e não viola o índice
  único parcial de e-mail.
- **Confirmação reforçada** (`EXCLUIR MINHA CONTA`) validada no backend, não só no front.
- **Aceite obrigatório** de termos/política no cadastro (backend valida `acceptedTerms`); marketing é
  opt-in explícito. Ver `privacy.md` e ADR-045.

## Feature Flags / Kill Switch (ADR-046)

- **Cliente nunca altera flags.** Endpoints de escrita atrás de RBAC `ManageFeatureFlags` (só
  Administrator); `ViewFeatureFlags` para Administrator/Auditor. Backend valida tudo.
- **Store recebe só flags públicas** (bloco `operational` do endpoint público) — nunca a lista interna.
- **Backend é a barreira real**: o front pode esconder o botão de pagamento, mas `CreatePaymentCommand`
  rejeita (409 `feature_disabled`) mesmo numa chamada direta à API.
- **Default seguro**: flag ausente ou banco indisponível → default do catálogo; não desliga checkout nem
  liga algo perigoso silenciosamente. Flags de pagamento/checkout são críticas (default ligado).
- **Auditoria** de toda alteração (`FeatureFlagChanged`), com motivo em flags críticas; sem segredos.
- **Webhook de pagamento fora da v1** (risco de divergência financeira ao pausar processamento). Ver
  `feature-flags.md` e ADR-046.

## Exportação de dados (ADR-047)

- **Permissões dedicadas** `ExportOrders`/`ExportCustomers`/`ExportProducts` (export tem risco maior que
  ver). Auditor **não** exporta. Backend valida RBAC — cliente comum não acessa.
- **LGPD:** cliente anonimizado é mascarado (inclusive em pedidos, via join ao cliente atual); **CPF/CNPJ
  só para Administrator**; **nunca** exporta cartão/tokens/secrets/metadata.
- **Limites + período obrigatório (pedidos)** evitam dumps massivos; 409 `export_limit_exceeded` quando
  excede.
- **Auditoria** de toda exportação (`DataExported`) sem registrar as linhas. Arquivo retornado direto
  (não salvo em local público). Ver `exports.md`.

## Logs e dados sensíveis (ADR-049)

Logs estruturados (JSONL) seguem a regra **logar IDs/refs, não dados pessoais**. **Não** são
logados: senha/hash, JWT/refresh/reset/confirmation token, header `Authorization`, API keys,
secrets, número de cartão/CVV, documento/endereço completos sem necessidade, body sensível ou
metadata bruta de provider com PII. Defesas: `SensitiveDataDestructuringPolicy` (redige
propriedades sensíveis de objetos `Store.*`), `LogSanitizer` (mascara e-mail/documento, encurta
exceção) e o request logging do Serilog que não registra headers/body. O `correlationId` é
exposto como **"Código de suporte"** (sem stack trace). Ver `observability.md`.
