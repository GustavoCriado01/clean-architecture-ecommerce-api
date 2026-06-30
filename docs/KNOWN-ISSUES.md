# Known Issues — registro de bugs e correções

Registro vivo de bugs encontrados, causa raiz, correção e data.
Itens resolvidos ficam no histórico para servir de referência (e evitar reincidência).

---

## Auditoria de prontidão comercial — 2026-06-19 (pontas soltas abertas)

Ver `docs/product-readiness.md` (estado) e `docs/roadmap.md` (plano). Severidade: 🔴 crítico · 🟠 alto · 🟡 médio · ⚪ baixo.

| ID | Categoria | Achado | Sev | Bloqueia venda? | Status |
|---|---|---|---|---|---|
| A-01 | Financeiro/Integração | Gateway de pagamento é `AlwaysApprove` (fake); em produção aprova tudo. Webhook off por padrão. | 🔴 | **Sim** (loja operacional) | Roadmap A |
| A-02 | Frete/Integração | Cotação e criação de envio são simuladas (sem Correios/Melhor Envio real). | 🔴 | **Sim** (loja operacional) | Roadmap A |
| A-03 | Fiscal | Sem emissão de NF-e real (módulo invoice interno). | 🟠 | **Sim** se vendido como "emite nota" | Roadmap A |
| A-04 | Segurança/Config | `appsettings.Development.json` versiona dev defaults (`admin123`, dev JWT key, senha `store`). Não são de produção; risco se reaproveitados. | 🟡 | Não | Documentado (troubleshooting) |
| A-05 | Testes | Sem E2E de navegador (Playwright); fluxos de dinheiro só cobertos por integração. | 🟡 | Não | Roadmap B |
| A-06 | Performance/UX | Storefront/Admin sem code-splitting (bundle > 500 KB). | 🟡 | Não | Roadmap B |
| A-07 | Observabilidade | 2ª leva de logs (e-mail/LGPD/flags/issues) e correlationId fora do HTTP pendentes. | 🟡 | Não | Roadmap B |
| A-08 | Operacional/UX | Kill switch `Emails.*` é "Planejada" (não desliga envio real). | 🟡 | Não | Roadmap B |
| A-09 | LGPD | Export de dados do próprio titular (art. 18) ausente; telefone anonimizado é placeholder (não nulo). | 🟡 | Não | Roadmap B/D |
| A-10 | Valor PME | Sem relatórios de gestão (ticket/margem/ABC), onboarding/wizard, status page, automações pós-venda. | 🟡 | Não (reduz valor) | Roadmap B/C |
| A-11 | Manutenção | Histórico do backend concentrado em 1 commit grande (trabalho não foi commitado incrementalmente). | ⚪ | Não | Aceito |

**Bugs pequenos corrigidos nesta auditoria:** nenhum novo (o código está limpo: sem `TODO/FIXME`, dev endpoints gateados, paginação com clamp [1,100], sem segredo real versionado). O bug latente de testes (MSW baseURL vs apiClient) já foi corrigido na separação do frontend (commit `7d52679` no repo `ecommerce-frontend`).

---

## KI-005 — Cartão aprovado não consumia reserva (oversell silencioso)

- **Status:** ✅ Resolvido
- **Data:** 2026-06-09
- **Áreas:** Application (pagamento/estoque)

- **Sintoma.** Pagamento aprovado por **cartão** (`CreatePaymentCommand`) marcava o
  pedido como `Paid` mas **não consumia a reserva** nem baixava o estoque físico —
  só o `simulate-approval` consumia. Resultado: estoque vendido duas vezes (oversell).
- **Causa raiz.** Dois caminhos de aprovação divergentes; o do cartão não chamava
  `ConsumeReservationsAsync`.
- **Correção (ADR-034).** Caminho único `IPaymentApprovalService` para checkout com
  cartão, `simulate-approval` e webhook — sempre consome reserva → paga → cria frete.

## KI-004 — `DbSet.Update` em entidade recém-`Add`ada → `DbUpdateConcurrencyException`

- **Status:** ✅ Resolvido
- **Data:** 2026-06-09
- **Áreas:** Application (`ShipmentService`)

- **Sintoma.** Aprovar pagamento retornava 500 (`DbUpdateConcurrencyException`: "expected
  to affect 1 row(s), but actually affected 0") ao criar o frete.
- **Causa raiz.** `ShipmentService` chamava `_shipments.Update(shipment)` sobre um
  `Shipment` recém-adicionado na mesma UnitOfWork; `DbSet.Update` força estado `Modified`
  → EF emite UPDATE de uma linha que ainda não existe.
- **Correção.** Remover os `Update` redundantes: entidades já rastreadas (Added ou
  carregadas) têm suas mutações persistidas pelo change tracker. Pego pelos testes de
  integração de pagamento.

---

## KI-003 — Resumo comercial zerado + UX/URL do botão de confirmação

- **Status:** ✅ Resolvido
- **Data:** 2026-06-04
- **Áreas:** Worker/Application (.NET), template de e-mail, config

1. **Resumo comercial reportava "nenhuma venda" mesmo com vendas no dia.**
   - **Causa raiz:** o cron roda às **22h BRT** (= 01h UTC do dia seguinte), mas o
     `CommercialSummaryService` calculava a janela no **dia UTC** (`_clock.UtcNow`).
     Às 22h BRT já é o dia seguinte em UTC → consultava a data errada → ~zero.
   - **Correção:** janela calculada no **fuso do negócio** (`America/Sao_Paulo`,
     configurável em `Email:ReportingTimeZoneId`), convertida para UTC na query.
     A data exibida passa a ser o dia comercial local.
   - **Teste:** `CommercialSummaryServiceTests.RunAsync_QueriesBrazilBusinessDay_NotUtcDay`.

2. **Botão "Confirmar meu e-mail" feio.** **Correção:** botão centralizado,
   logo abaixo do código, padding maior, cantos arredondados e `text-decoration:none`
   (`ButtonHrefAlways` em `EmailTemplateSeed`).

3. **Clicar no botão levava a `http:///verify-email?...` (URL inválida).**
   - **Causa raiz:** sem `WebsiteUrl`, o link caía no fallback **relativo**
     `/verify-email?...` — clientes de e-mail não resolvem URL relativa e a
     transformam em `http:///`.
   - **Correção:** configurado `Branding:WebsiteUrl=http://localhost:3000` no Worker
     (quem compõe o e-mail) e na API (dev). O link agora é **absoluto**. Em
     produção, configure `Branding:WebsiteUrl` (ou `StoreSettings.WebsiteUrl`).

**Nota de operação (seed de templates):** após o seed atualizar um template,
`UpdatedAt != CreatedAt` e o upgrade automático para versões futuras do seed é
**suprimido** (preserva edições do operador). Para forçar uma nova versão em
dev, apague a linha em `EmailTemplates` e reinicie a API (re-semeia).

---

## KI-001 — Imagem de produto não renderiza (Admin e Storefront)

- **Status:** ✅ Resolvido
- **Data da correção:** 2026-06-03
- **Severidade:** Alta (feature de imagens inutilizável no navegador)
- **Áreas:** Frontend (storefront + admin), integração Storage → Backend → Frontend

### Sintoma
Após migrar o storage para Cloudflare R2:
- Upload concluía com sucesso.
- Arquivo aparecia corretamente no bucket R2.
- Banco registrava a imagem.
- **Mas** a imagem **não renderizava** nem no painel admin nem na storefront.

### Investigação (fluxo completo Frontend → API → Banco → R2 → API → Frontend)
- `GET /api/products/{id}/images` retorna `url` e `thumbnailUrl` **absolutas e públicas**. ✅
- `GET /api/products/{id}` retorna o array `images` com as URLs. ✅
- `GET /api/products` retorna `mainImageUrl` absoluta na listagem. ✅
- A URL pública do R2 responde `HTTP 200` com `content-type: image/webp` (testado via curl). ✅
- DTO/serialização corretos; o frontend lê os campos certos
  (`mainImageUrl`, `url`, `thumbnailUrl`) e passa direto para `<img src>`. ✅
- **Porém** o `<img>` era bloqueado pelo navegador.

### Causa raiz
O **Content-Security-Policy** dos frontends declarava:
```
img-src 'self' data: blob:
```
Ou seja, **só** permitia imagens da própria origem, `data:` e `blob:`.
As imagens estão no domínio externo do R2 (`https://pub-*.r2.dev`), então o
**navegador bloqueava o carregamento** — mesmo a URL respondendo 200.
Por isso funcionava no `curl` (que ignora CSP) mas não na tela.

O CSP estava replicado em vários arquivos por app:
`index.html` (meta http-equiv, ativo inclusive em dev), `vercel.json`,
`netlify.toml` e `staticwebapp.config.json`.

### Correção
Adicionado `https:` à diretiva `img-src` nos 8 arquivos
(4 do storefront + 4 do admin):
```
img-src 'self' data: blob: https:
```
Permite imagens de qualquer origem HTTPS (R2 hoje, ou um domínio CDN custom
amanhã) sem hardcodar o bucket — consistente com o `connect-src ... https:`
que já existia.

### Verificação
- CSP servido pelos dev servers passou a conter `img-src 'self' data: blob: https:`.
- A URL pública do R2 responde `200 image/webp`.
- Componentes (`ProductImage`, `ProductCard`, `ProductDetailPage`,
  `ProductImageUpload`) passam a URL absoluta direto ao `<img src>`.

### Testes de regressão adicionados
- Frontend (storefront + admin): `src/tests/csp.test.ts` — garante que o
  `img-src` do `index.html` permite imagens HTTPS externas.
- Backend: `ProductImagesEndpointsTests.UploadImage_Returns_AbsolutePublicUrl_NotStorageKey`
  — garante que a API devolve URL **absoluta** (não StorageKey / não relativa).

---

## KI-000 — (referência) Reembolso marcava status errado no Pedido

- **Status:** ✅ Resolvido (anterior a esta auditoria)
- **Resumo:** ao reembolsar, o status `Reembolsado` pertence ao **pagamento**;
  o **pedido** deve ficar `Cancelado`. Mantido aqui como regra de não-regressão
  (ver B.11 no `QA-MANUAL-TEST-PLAN.md`).

---

## KI-002 — Hotfix telefone + confirmação de e-mail

- **Status:** ✅ Resolvido
- **Data:** 2026-06-03
- **Áreas:** Domínio/Application (.NET), storefront, e-mail

Conjunto de inconsistências achadas nos testes manuais:

1. **Telefone não era celular.** Perfil/cadastro aceitavam fixo (10 dígitos) e
   DDI. **Correção:** celular BR obrigatório `(00) 00000-0000` (11 dígitos) no
   backend (`Customer.SetPhone` + validators) e no frontend (helpers
   `maskMobilePhone`/`unmaskPhone`/`isValidMobilePhone` + schemas Zod).
   Efeito colateral corrigido: o **admin seed** tinha telefone placeholder
   `00000000000` (inválido na nova regra) e quebrava o startup — ajustado para
   `11999999999`.
2. **Botão "Confirmar e-mail" do bloqueio >30 dias não disparava o código** (só
   navegava). **Correção:** centralizado em `useEmailConfirmationActions()`;
   todos os botões disparam resend + toast + `/verify-email?email=`.
3. **Usuário criado no checkout não tinha caminho para confirmar.**
   **Correção:** card "Confirme seu e-mail" no perfil quando `EmailConfirmed=false`.
4. **E-mail de confirmação sem botão/link.** **Correção:** botão "Confirmar meu
   e-mail" com fallback relativo quando não há WebsiteUrl (ver `EMAILS.md`).
5. **`/verify-email` agora** aceita `?email=`, mantém campo editável, foca no
   código e atualiza sessão/`/me` após confirmar.

**Testes de regressão:** `CustomerTests` (celular válido/ fixo rejeitado/ DDI
rejeitado), `masks.test.ts` (mask + `isValidMobilePhone`), `HtmlEmailComposerTests`
(botão + URL absoluta/relativa + código), `EmailConfirmationBanner.test.tsx` e
`ProfilePage.test.tsx` (resend + redireciono `/verify-email?email=`),
`VerifyEmailPage.test.tsx` (e-mail via querystring).
