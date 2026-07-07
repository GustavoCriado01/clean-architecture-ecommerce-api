# Integração Melhor Envio — Plano (ADR-054)

> Status: **planejamento aprovado**, implementação por fases.
> Docs relacionados: [`EXECUTADO.md`](./EXECUTADO.md) · [`MELHORIAS-FUTURAS.md`](./MELHORIAS-FUTURAS.md) · [`../shipping.md`](../shipping.md) · [`../feature-flags.md`](../feature-flags.md)
> Referência oficial: https://docs.melhorenvio.com.br/docs/introducao-a-api

## Decisões travadas
1. **Escopo completo:** cotação **+** geração/impressão de etiqueta **+** rastreio **+** cancelamento.
2. **Conta única da loja** (um vendedor Melhor Envio). Multi-conta fica como melhoria futura.
3. **Token OAuth criptografado em repouso.** O `Services/Vault` atual é um cofre de *alias de cartão* (`IPaymentMethodVault`), então será adicionado um **`ISecretProtector`** no mesmo namespace `Services/Vault`, backed por **ASP.NET Core Data Protection**; a chave/keyring vem de **variável de ambiente** (nunca commitada).
4. **Feature flag `Shipping.MelhorEnvioEnabled`** — ligada por padrão (`DefaultValue: true`), desligável pela tela de Feature Flags do Admin. Desligar degrada para o cálculo interno (`ConfigurableShippingService`/`FakeShippingProvider`) sem quebrar o checkout.

## Como encaixa na arquitetura existente
| Conceito Melhor Envio | Abstração | Hoje | Depois |
|---|---|---|---|
| `POST /api/v2/me/shipment/calculate` | `IShippingService.CalculateAsync` | `ConfigurableShippingService` | `MelhorEnvioShippingService` (selecionado por flag) |
| cart → checkout → generate → print → cancel | `IShippingProvider` | `FakeShippingProvider` | `MelhorEnvioShippingProvider` |
| resiliência / fallback estimado | `ResilientShippingService` + `ResiliencePipelines.ShippingQuote` | existe | reaproveitado |
| kill switch | flags `Shipping.*` | existe | + `Shipping.MelhorEnvioEnabled` |

Princípio: **flag ligada** ⇒ Melhor Envio é o provider; **flag desligada** ⇒ degrada para o cálculo interno já existente.

## OAuth (authorization_code, conta única)
1. Admin clica **Conectar** → backend monta a `authorize` URL com `state` anti-CSRF.
2. Callback recebe `code` → troca por `access_token` (30d) / `refresh_token` (45d).
3. Tokens persistidos **cifrados** (`ISecretProtector`), nunca em log.
4. **Job diário no Worker** (Hangfire, `DisableConcurrentExecution`) faz refresh-ahead; falha abre `OperationalAlert` (`MelhorEnvioDisconnected`).

Endpoints sandbox: base `https://sandbox.melhorenvio.com.br`, OAuth `/oauth/authorize` e `/oauth/token`, API `/api/v2/me/...`. Header obrigatório `User-Agent` com contato + `Authorization: Bearer`.

## Fases
- **Fase 1 — Config & flag:** `MelhorEnvioOptions` (BaseUrl/ClientId/ClientSecret/RedirectUri/Scopes/UserAgent/Sandbox), `FeatureFlagKeys.Shipping.MelhorEnvioEnabled` + catálogo, seção `MelhorEnvio` no `appsettings.Development.json`.
- **Fase 2 — OAuth + persistência:** `ISecretProtector` (DataProtection), entidade `MelhorEnvioCredential` + repo + EF config + **migration `AddMelhorEnvioCredential`** (criada **e aplicada** no banco local), `MelhorEnvioTokenService` (exchange/refresh), `MelhorEnvioController` (`authorize-url`/`callback`/`status`/`disconnect`, RBAC Administrator), `MelhorEnvioTokenRefreshJob`.
- **Fase 3 — Cotação:** `MelhorEnvioClient` (typed HttpClient, padrão ViaCep/Resend), `MelhorEnvioShippingService`, `ShippingServiceSelector` (flag) por dentro do `ResilientShippingService`, wiring no DI.
- **Fase 4 — Envio/etiqueta:** `MelhorEnvioShippingProvider` (create = cart→checkout→generate→print; cancel), `ShippingProviderSelector` por flag, respeitando `Shipping.ShipmentCreationEnabled`/`AutomaticShipmentCreationEnabled`.
- **Fase 5 — Frontend Admin:** feature `features/integrations/melhor-envio` + página **Integrações → Melhor Envio** (status/autorizar/desconectar/ambiente), rota e menu, RBAC Administrator.
- **Fase 6 — Frontend Storefront:** ajuste em `ShippingPreview.tsx` para exibir transportadora/serviço + badge "estimado".
- **Fase 7 — Testes:** unit (mapping, refresh de token, seletores, mapeamento de erros), integração (callback, cotação via stub HTTP, flag on/off, create/cancel, token expirado→refresh), frontend (página de integração + display de frete).
- **Fase 8 — Fechamento:** ADR-054 em `docs/decisions.md`, `99-PROGRESSO.md`, checklists, atualizar `EXECUTADO.md`.

## Comandos de validação
```bash
dotnet build
dotnet ef migrations add AddMelhorEnvioCredential -p src/Store.Infrastructure -s src/Store.Api
dotnet ef database update -p src/Store.Infrastructure -s src/Store.Api
dotnet test
# frontend (via nvm):
cd ../ecommerce-frontend/frontend/admin-panel && npx vitest run
cd ../ecommerce-frontend/frontend/storefront && npx vitest run
```

## Arquivos previstos
**Criar (backend):** `Options/MelhorEnvioOptions.cs`, `Services/Vault/ISecretProtector.cs` (+ impl DataProtection), `Domain/Shipping/MelhorEnvioCredential.cs`, repo + EF config + migration, `Services/Shipping/MelhorEnvio/{MelhorEnvioClient,MelhorEnvioShippingService,MelhorEnvioShippingProvider,MelhorEnvioTokenService,ShippingServiceSelector,ShippingProviderSelector,MelhorEnvioMapping}.cs`, `Controllers/Integrations/MelhorEnvioController.cs`, `Store.Worker/Jobs/MelhorEnvioTokenRefreshJob.cs` + testes.
**Alterar (backend):** `FeatureFlagKeys`, `FeatureFlagCatalog`, `DependencyInjection`, `ResiliencePipelineRegistration`, `appsettings*.json`, `LogEvents`, (opcional) `OperationalAlertType`.
**Criar (admin):** `features/integrations/melhor-envio/*`, `pages/integrations/MelhorEnvioPage.tsx` + rota/menu/testes.
**Alterar (storefront):** `components/storefront/ShippingPreview.tsx` (+ tipos).

## Segurança / segredos
- `ClientSecret` e tokens **nunca** em código, log ou resposta de API.
- `ClientId`/`ClientSecret`/keyring do Data Protection por **env var**.
- `state` anti-CSRF obrigatório no fluxo OAuth; `redirect_uri` idêntico ao cadastrado.
