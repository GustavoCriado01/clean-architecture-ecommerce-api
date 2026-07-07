# Integração Melhor Envio — Executado (log de progresso)

> Registro do que **já foi implementado**, fase a fase. Atualizar ao fim de cada fase.
> Plano: [`PLANO.md`](./PLANO.md) · Melhorias: [`MELHORIAS-FUTURAS.md`](./MELHORIAS-FUTURAS.md)

## Legenda
✅ concluído · 🚧 em andamento · ⬜ não iniciado

## Status geral
| Fase | Descrição | Status |
|---|---|---|
| 0 | Cadastro sandbox + planejamento + docs + memória | ✅ |
| 1 | Config & feature flag | ✅ |
| 2 | OAuth + persistência cifrada (`ISecretProtector`) | ✅ |
| 3 | Cotação (`IShippingService`) | ✅ |
| 4 | Envio/etiqueta (`IShippingProvider`) + job de refresh | ✅ |
| 5 | Frontend Admin (Integrações → Melhor Envio) | ✅ |
| 6 | Frontend Storefront (display de frete) | ✅ |
| 7 | Testes (unit + integração + frontend) | ✅ |
| 8 | ADR-054 + progresso + checklists | ✅ |

## Fase 0 — concluída
- URLs sandbox confirmadas na doc oficial (site, `/oauth/authorize`, `/oauth/token`, API `/api/v2/me/...`).
- URLs públicas via quick tunnel levantadas para registrar o app no sandbox (site + callback via proxy `/api`→:8080). **Observação:** URL do quick tunnel muda a cada `dev-up.sh` — reconfigurar o callback no painel a cada restart até subir homologação com URL fixa.
- Callback planejado: `/api/integrations/melhor-envio/callback` (ainda **não** existe no backend — será criado na Fase 2).
- Arquitetura de frete mapeada: `IShippingService` (cotação) + `IShippingProvider` (etiqueta), já decorados por `ResilientShippingService` e kill switches.
- Ajuste de decisão: `Services/Vault` atual é cofre de alias de cartão; token OAuth usará **novo `ISecretProtector` (Data Protection)** no mesmo namespace.

## Registro por fase
_(preencher conforme implementa: arquivos criados/alterados, migration aplicada, contagem de testes verdes, comandos de validação executados.)_

### Fase 1 — ✅ (config & feature flag)
**Criados:**
- `src/Store.Infrastructure/Options/MelhorEnvioOptions.cs` — Options Pattern (BaseUrl/Sandbox/ClientId/ClientSecret/RedirectUri/Scopes/UserAgent/TimeoutSeconds). Segredos por env var (`MelhorEnvio__ClientSecret`).

**Alterados:**
- `FeatureFlagKeys.cs` — `Shipping.MelhorEnvioEnabled`.
- `FeatureFlagCatalog.cs` — entrada no catálogo (DefaultValue `true`, IsCritical, RequiresReasonToChange, IsPublic `false`) + adicionada temporariamente a `NotYetEffective` (ADR-048: botão não mente). **Sai de `NotYetEffective` na Fase 3.**
- `appsettings.json` — seção `MelhorEnvio` (sandbox, ClientId/Secret vazios → env var).
- `appsettings.Development.json` — override sandbox + RedirectUri dev.
- `DependencyInjection.cs` — `AddOptions<MelhorEnvioOptions>().Bind(...)`.

**Validação:** `dotnet build` ✅ (0 warn/0 err); testes de feature flags **30 verdes** (25 unit + 5 integração).
**Sem migration** nesta fase.

### Fase 2 — ✅ (OAuth + persistência cifrada)
**Cripto (reaproveitando namespace `Services/Vault`):**
- `ISecretProtector` (Application) + `AesGcmSecretProtector` (AES-256-GCM, envelope nonce|tag|cipher; chave por env `SecretProtection__Key`, fallback dev derivado com aviso) + `SecretProtectionOptions`.

**Domínio/persistência:**
- `MelhorEnvioCredential` (conta única; tokens opacos/cifrados; regras de expiração/refresh) + repo (interface/impl) + EF config + **migration `AddMelhorEnvioCredential` criada e APLICADA** (`20260702200304`).
- DbSet `MelhorEnvioCredentials` no `StoreDbContext`.

**OAuth:**
- `MelhorEnvioClient` (HttpClient tipado, `/oauth/token` exchange+refresh; 5xx/429→transitório, 4xx→reautorizar; nunca loga segredo).
- `MelhorEnvioAuthService`: authorize URL com `state` assinado (cifrado, TTL 10min, stateless), callback, status, disconnect, `GetValidAccessTokenAsync` (refresh-ahead 2 dias), `RefreshAsync`.
- `MelhorEnvioController` (`/api/integrations/melhor-envio`): `authorize-url`/`status`/`disconnect` (RBAC) + `callback` (anônimo, protegido pelo state).

**RBAC:** `Permission.ViewIntegrations`/`ManageIntegrations` (Administrator herda automaticamente; demais roles não).

**DI:** protector (singleton), repo (scoped), HttpClient tipado (BaseAddress/UserAgent/timeout), auth service (scoped), options `SecretProtection`.

**Validação:** `dotnet build` ✅; **unit 875 verdes** (18 novos: 5 cripto + 5 entidade + 8 auth service); **integração 313 verdes** (migration aplica em banco limpo + DI resolve).

**Correção colateral (não relacionada):** teste `ListRoles_ReturnsAllRoles_IncludingAuditor` estava desatualizado desde o commit `db54384` (rbac restringiu Feature Flags ao Administrator) — alinhado para esperar `{ViewAuditLog, ViewDataPrivacy}`.

**Pendências herdadas para fases seguintes:** job diário de refresh no Worker (a lógica de refresh-ahead on-demand já cobre a correção; o job é rede de segurança) → movido para junto da Fase 4/Worker.

### Fase 3 — ✅ (cotação)
**Criados:**
- `MelhorEnvioClient.CalculateAsync` + DTOs `MelhorEnvioQuoteOption`/`MelhorEnvioCompany` (`POST /api/v2/me/shipment/calculate`, Bearer; 5xx/429→transitório).
- `MelhorEnvioShippingService` (`IShippingService`): pacote único (dims padrão, peso = peso/item × qtd), escolhe a opção válida **mais barata**, mapeia custo/prazo/nome do serviço; erros `melhor_envio_origin_missing`/`no_options`.
- `ShippingServiceSelector` (`IShippingService`): flag ON → Melhor Envio, OFF → `ConfigurableShippingService`.

**Alterados:**
- `MelhorEnvioOptions` — `FromPostalCode`, pacote padrão (peso/dimensões), `Currency`.
- `appsettings.json` — seção `MelhorEnvio` com origem/pacote (sandbox `01001000`).
- `DependencyInjection` — cadeia de frete passou de **Singleton → Scoped** (caminho ME depende do auth service scoped); `ResilientShippingService` agora embrulha o `ShippingServiceSelector`.
- `FeatureFlagCatalog` — **`MelhorEnvioEnabled` removida de `NotYetEffective`** (flag agora tem efeito real).

**Validação:** `dotnet build` ✅; **unit 880 verdes** (5 novos: cotação + selector); **integração 313 verdes** (host sobe → sem captive dependency no novo grafo scoped).

**Nota:** um refresh de token que caia dentro do orçamento de 3s da pipeline de cotação pode, naquele request, cair no fallback estimado; o job de refresh proativo (Fase 4) mitiga.

### Fase 4 — ✅ (envio/etiqueta + job de refresh)
**Criados:**
- `MelhorEnvioClient`: `AddToCartAsync`/`CheckoutAsync`/`GenerateAsync`(rastreio best-effort)/`CancelAsync` + helpers `SendAuthedAsync`/`EnsureNonTransientSuccess` (5xx/429→transitório, 4xx→recusa).
- `MelhorEnvioShippingProvider` (`IShippingProvider`): carrega o pedido, valida remetente, re-cota p/ obter o id do serviço (casa com o nome contratado, senão o mais barato), cart→checkout→generate; cancel. Transitório re-lançado (pipeline re-tenta); recusa → `Success=false`.
- `ShippingProviderSelector` (`IShippingProvider`): flag ON → Melhor Envio, OFF → `FakeShippingProvider`.
- `MelhorEnvioTokenRefreshJob` (Worker, diário 4h, `DisableConcurrentExecution`) → `EnsureValidAsync` (refresh-ahead sem expor token).

**Alterados:**
- `MelhorEnvioOptions` + `MelhorEnvioSenderOptions` (remetente da loja) + appsettings (bloco `Sender`, vazio → env var).
- `IMelhorEnvioAuthService.EnsureValidAsync` (interface + impl).
- `DependencyInjection` — `IShippingProvider` de Singleton→**Scoped** via selector.
- `Store.Worker/Program.cs` — registro do job diário.

**Validação:** `dotnet build` (API+Worker) ✅; **unit 886 verdes** (6 novos: provider/cancel/guardas/transitório); **integração 313 verdes**.

**Limitações v1 (documentadas em MELHORIAS-FUTURAS):** cancelamento segue a flag atual (não a origem do envio); sem idempotência no carrinho do ME (retry após falha parcial pode duplicar) — o guard de 1-frete-por-pedido do `ShipmentService` mitiga o caso comum.

### Fase 5 — ✅ (frontend Admin)
**Criados (admin-panel):**
- `features/integrations/melhor-envio/{types,services,hooks}.ts` — status/authorize-url/disconnect via apiClient + React Query.
- `pages/integrations/MelhorEnvioPage.tsx` — status (Conectado/Desconectado, Sandbox/Produção, conta, expirações, escopos), botões Conectar/Reconectar (redireciona pra authorize URL) e Desconectar (diálogo de confirmação). Gated por `ManageIntegrations`.
- `pages/integrations/MelhorEnvioPage.test.tsx` — 3 testes (conectado/desconectado/desconexão).

**Alterados:**
- `lib/permissions.ts` — `ViewIntegrations`/`ManageIntegrations` no mirror + lista do Administrator.
- `lib/adminNav.ts` — item "Melhor Envio" (ícone Truck, `ViewIntegrations`).
- `routes/index.tsx` — rota `integrations/melhor-envio` guardada por `ViewIntegrations`.

**Validação:** `tsc --noEmit` ✅; suíte admin **170 verdes** (3 novos).

### Fase 6 — ✅ (storefront: display de frete)
**Alterados (storefront):**
- `ShippingPreview.tsx` — prop `serviceName`; exibe a transportadora/serviço ao lado do custo (o badge "estimado" já existia via `CartSummary`, ADR-039).
- `CartSummary.tsx` — `serviceName` no prop `shipping` + repasse ao preview.
- `CheckoutPage.tsx` — `serviceName` no `ShippingState`, populado de `calcShipping.data.serviceName` e passado ao `CartSummary`.
- `ShippingPreview.test.tsx` — caso novo (exibe nome do serviço).

O tipo `ShippingQuote` já expunha `serviceName`/`isEstimated`/`message` (Fase 3), então foi só threading de dados/UI.

**Validação:** `tsc --noEmit` ✅; suíte storefront **237 verdes** (1 novo).

### Fase 7 — ✅ (testes de integração)
`tests/Store.IntegrationTests/Api/MelhorEnvioIntegrationTests.cs` (7 testes, host real + Postgres):
- status (admin) desconectado; authorize-url com params OAuth; RBAC (Support→403, anônimo→401); callback com state adulterado → página de erro; disconnect (não conectado)→204.
- **Happy-path OAuth completo**: HttpClient do Melhor Envio stubado via `WithWebHostBuilder`+`ConfigurePrimaryHttpMessageHandler` → authorize-url→state→callback(code)→token→persiste cifrado→status conectado. Valida controller + DI + `ISecretProtector` + migration num host completo.

Unit/componente das Fases 1–6 já cobriam cripto, entidade, auth service, cotação, selector, provider, página Admin e display do storefront.

**Totais ao fim da Fase 7:** unit **886** · integração **320** · admin **170** · storefront **237** — todos verdes.

### Fase 8 — ✅ (fechamento)
- **ADR-054** registrado em `docs/decisions.md`.
- `99-PROGRESSO.md` e `02-CHECKLIST-GERAL.md` atualizados com a seção Melhor Envio.
- Memória do projeto marcada como CONCLUÍDA.

## Integração CONCLUÍDA ✅ (ADR-054)
8 fases entregues (backend + frontend + testes). Totais verdes: **unit 886 · integração 320 · admin 170 · storefront 237**. Migration `AddMelhorEnvioCredential` aplicada.

**Checklist de go-live** (ver também `PLANO.md` e `MELHORIAS-FUTURAS.md`):
1. Registrar o app no painel **sandbox** do Melhor Envio; definir env vars `MelhorEnvio__ClientId`/`__ClientSecret`, `MelhorEnvio__Sender__*`, `MelhorEnvio__FromPostalCode`, `SecretProtection__Key` (32 bytes Base64).
2. Ajustar a **URL de callback** cadastrada a cada mudança do quick tunnel (até subir homologação com URL fixa).
3. Conectar pela tela Admin (Integrações→Melhor Envio) e validar cotação/etiqueta no sandbox.
4. Para produção: `MelhorEnvio__BaseUrl` = produção + `Sandbox=false`; nova autorização (sandbox↔prod não se comunicam).
