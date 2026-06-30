# Avaliação de Prontidão Comercial — E-commerce para PMEs

> Auditoria honesta do produto inteiro (backend + storefront + admin + worker + docs).
> Não é marketing: é a visão de quem **compraria e dependeria** deste sistema para vender,
> receber, operar e atender. Data da auditoria: 2026-06-19.

## Nota de prontidão comercial: **6.5 / 10**

- **Engenharia / qualidade técnica:** ~9/10 (Clean Architecture real, domínio rico, 809 unit + 304 integração + 382 frontend verdes, observabilidade com correlação, idempotência, resiliência, RBAC, auditoria, LGPD).
- **Prontidão para transacionar de verdade (vender e receber):** ~4/10 — **bloqueada pelas integrações simuladas** (pagamento, frete e fiscal são *fakes* configuráveis).
- **Experiência de produto (UX/operação):** ~7.5/10 (fluxos profissionais, mensagens humanas, alertas acionáveis; falta polimento de onboarding, alguns estados e E2E de navegador).

**Veredito:** **NÃO recomendo vender como "loja que processa pagamentos hoje".** O software é
**excelente como plataforma**, mas **não cobra dinheiro de verdade** (gateway `AlwaysApprove`),
**não cota/gera frete real** e **não emite NF-e real**. Para vender a uma PME que vai operar de
verdade, a **Fase A** (integrações reais) é obrigatória. Como **produto de engenharia / base
para revenda white-label**, já é vendável com ressalvas explícitas.

## O que está EXCELENTE

- **Arquitetura limpa de verdade:** Domain sem dependência de EF/ASP.NET; Application com CQRS manual; Infrastructure isolada. Sem dívida de `TODO/FIXME`.
- **Consistência transacional e resiliência:** idempotência de checkout/pagamento (`Idempotency-Key` + unicidade no banco), reserva→consumo de estoque, estoque nunca negativo (clamp + `xmin`), pagamento atrasado não reabre pedido, estorno automático, Polly (timeout/retry/fallback).
- **Operação observável:** `OperationalAlert` (acionável) + `OrderOperationalIssue` + `AdminAuditLog`/`AdminAccessLog` + **logs estruturados JSONL com `correlationId` ponta a ponta** (ADR-049) e "Código de suporte".
- **Segurança/LGPD base:** RBAC por permissão + Auditor segregado, rate limit, CSP/HSTS, anonimização idempotente, consentimento, exportação que respeita anonimização, **sem segredos reais versionados**, dev endpoints gateados a `Development`.
- **Proteção contra erro humano** (ADR-044) e **feature flags honestas** (ADR-048: flag "Planejada" não pode ser ligada).
- **Testes sérios:** 809 unit + 304 integração (Testcontainers) + 220 storefront + 162 admin.

## O que está BOM, mas pode melhorar

- **Documentação** ampla e coerente com o código, mas dispersa para um comprador (falta um "índice comercial"/troubleshooting — sendo criado).
- **Admin** cobre tudo, mas é "painel de dados": falta onboarding/wizard e alguns relatórios de gestão (margem/ticket/curva ABC).
- **Storefront** profissional, mas **sem code-splitting** (bundle > 500 KB) e sem E2E de navegador.
- **E-mail** envia de verdade (Resend) ou Fake, mas o **kill switch `Emails.*` é "Planejada"** (não desliga envio) — coerente com o roadmap, mas é um controle que ainda não age.

## O que está PERIGOSO (atenção antes de vender)

1. **Pagamento simulado (`PaymentGateway:Mode=AlwaysApprove`)** — em produção, **aprova tudo** se não houver gateway real. Webhook **desligado por padrão**. *Risco financeiro direto.*
2. **Frete simulado** — cotação e criação de envio são *fake*; sem Correios/Melhor Envio real, o cliente vê valores/prazos fictícios.
3. **NF-e** — módulo de invoice é interno/sem integração fiscal real (risco fiscal/legal se vendido como "emite nota").
4. **Secrets de dev versionados** em `appsettings.Development.json` (`admin123`, `dev-only-secret-key…`, senha local `store`) — **não são de produção**, mas precisam ser claramente "dev-only" e **nunca** reaproveitados (produção via env/Key Vault).

## O que está INCOMPLETO

- Integrações reais (pagamento/frete/fiscal). 2ª leva de logs (e-mail/LGPD/flags/issues). E2E de navegador. Export LGPD do próprio titular (art. 18). Code-splitting do frontend. Onboarding/setup.

## O que IMPEDE venda (como "loja operacional")

- Pagamento real, frete real, fiscal real (Fase A). Sem isso, não dá para uma PME operar de verdade.

## O que NÃO impede venda, mas reduz valor percebido

- Ausência de relatórios de gestão, onboarding, E2E, code-splitting, status page interna, automações de pós-venda.

## O que seria DIFERENCIAL competitivo para PME

- Setup wizard + multi-loja/white-label, relatórios de margem/ticket/ABC, alertas inteligentes de operação, automações de pós-venda (recompra, avaliação), integração ERP/fiscal, status page interna, customização visual self-service.

## Caminho para nota 10

Fase A (bloqueadores comerciais) → Fase B (produto profissional forte) → Fase C (diferenciais premium) → Fase D (roadmap pós-venda). Ver `docs/roadmap.md`. Pontas soltas detalhadas em `docs/KNOWN-ISSUES.md`.
