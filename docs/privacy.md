# Privacidade / LGPD (ADR-045)

> ⚠️ **Aviso jurídico.** Este documento descreve a implementação **técnica e operacional** de privacidade.
> Não substitui análise jurídica, política de privacidade revisada por advogado nem avaliação
> fiscal/contábil. Os textos das páginas `/privacy` e `/terms` são **placeholders** e devem ser
> revisados por um profissional antes de produção.

## Visão geral

A v1 entrega uma camada inicial de conformidade: transparência, **aceite de termos/política no
cadastro**, **consentimento de marketing** opcional e reversível, **solicitação de exclusão de conta**
com **aprovação do Admin** e **anonimização básica** que remove/mascarra dados pessoais **preservando**
pedidos, pagamentos, auditoria e obrigações fiscais.

## Dados pessoais e o que acontece na anonimização

| Dado | Onde | Anonimização (ADR-045) |
|---|---|---|
| Nome | `Customer.Name` | → `Cliente Anonimizado` |
| E-mail | `Customer.Email` (índice único parcial `WHERE IsDeleted=false`) | → `deleted-customer-{id}@anonymous.local` (único por id) |
| Telefone | `Customer.Phone` (coluna NOT NULL) | → placeholder mascarado (não é dado real) |
| Documento / tipo (CPF/CNPJ, PF/PJ) | `Customer.Document`/`Type` | → `null` |
| Senha | `Customer.PasswordHash` | → `null` (login impossível) |
| Tokens (reset/confirmação) | `Customer.*Code` | → `null` |
| Consentimento de marketing | `Customer.AcceptsMarketingEmails` | → `false` |
| Endereços salvos | `CustomerAddress` (owned) | **removidos** |
| Carrinho ativo | `Cart` | **esvaziado** |
| Wishlist | `CustomerWishlistItem` | **removida** |
| Recuperação de carrinho | `AbandonedCartRecovery` | **encerrada** + nunca mais elegível (filtro exclui anonimizado) |

### Preservado por obrigação legal/operacional/fiscal/auditoria

`Order` e seus **snapshots históricos** (nome/e-mail/endereço/documento congelados na compra — ADR-037),
`Payment`, `OrderInvoice`, `InventoryMovement`, `FinancialReconciliation*` e `AdminAuditLog`. Pedido é
**documento histórico**: comprova compra, entrega, pagamento, suporte, antifraude e defesa legal. No
Admin, registros de cliente anonimizado exibem o badge **"Cliente anonimizado"**.

## Por que não fazemos hard delete

Apagar fisicamente o cliente quebraria pedidos, relatórios financeiros, reconciliação e a trilha de
auditoria, além de violar a retenção fiscal. Por isso a v1 faz **anonimização** (remove o dado pessoal
do cadastro) e **mantém** o documento histórico do pedido.

## Anonimização ≠ soft delete

- **Soft delete (ADR-038):** bloqueio operacional feito pelo Admin (`IsDeleted`); **preserva** a PII.
- **Anonimização (ADR-045):** estado LGPD (`IsAnonymized`); **remove/mascarra** a PII. A v1 **não** seta
  `IsDeleted` ao anonimizar — são conceitos distintos. O login é bloqueado por
  `CanLogin = !IsAnonymized && !IsDeleted`.

## Fluxo de exclusão (Opção B — com aprovação)

1. Cliente abre **Privacidade e dados** (`/account/privacy`).
2. Clica em "Solicitar exclusão", lê os impactos e **digita `EXCLUIR MINHA CONTA`** (validado no backend).
3. Cria-se `DataPrivacyRequest(AccountDeletion, Pending)` e `Customer.DeletionRequestedAt`. Só uma
   pendência por cliente (índice único parcial).
4. O cliente pode **cancelar** enquanto `Pending`.
5. Admin (tela **Privacidade / LGPD**) **aprova** (confirmação) → anonimiza → `Completed`; ou **rejeita**
   com **motivo obrigatório** → `Rejected` (libera a marca de exclusão).
6. Após anonimização, o cliente **não consegue mais logar**.

`DataPrivacyRequest` guarda `CustomerNameSnapshot`/`CustomerEmailSnapshot` para o Admin continuar
identificando a solicitação **após** a anonimização.

## Consentimentos

- **Cadastro:** aceite **obrigatório** de Termos + Política (versão registrada via `Privacy:TermsVersion`/
  `PrivacyPolicyVersion`). Marketing é **opt-in explícito** (checkbox separado, não pré-marcado). O
  checkout convidado, que cria conta, também coleta o aceite.
- **Minha conta:** ver consentimentos e ligar/desligar marketing a qualquer momento.

## Bloqueio de login e tokens

JWT é stateless e de curta duração; **não há refresh token persistido**. A anonimização anula
senha/códigos e bloqueia novos logins. **Tokens já emitidos expiram naturalmente** — uma denylist de
JWT está fora da v1 (limitação conhecida).

## RBAC

| Papel | `ViewDataPrivacy` | `ManageDataPrivacy` |
|---|---|---|
| Administrator | ✅ | ✅ (aprova/rejeita/anonimiza) |
| Auditor | ✅ (somente leitura) | ❌ |
| Support / Finance / Logistics | ❌ | ❌ |

## Endpoints

**Cliente** (`Authorize` CustomerOrAdmin; cada um só acessa os próprios dados):
`GET /api/account/privacy`, `PUT /api/account/privacy/marketing-consent`,
`POST /api/account/privacy/delete-request`, `POST /api/account/privacy/delete-request/cancel`.

**Admin** (`ViewDataPrivacy`; aprovar/rejeitar exigem `ManageDataPrivacy`):
`GET /api/admin/data-privacy-requests`, `GET /api/admin/data-privacy-requests/{id}`,
`POST /api/admin/data-privacy-requests/{id}/approve`, `POST /api/admin/data-privacy-requests/{id}/reject`.

## Auditoria

`AdminAuditLog` em **aprovar** (`DataPrivacyRequestApproved`), **rejeitar** (`DataPrivacyRequestRejected`)
e **anonimizar** (`CustomerAnonymized`). Eventos do cliente (solicitar/cancelar/alterar marketing) são
logados tecnicamente. **Não** gravamos PII em excesso no log (usamos `CustomerId` e snapshots mínimos).

## Limitações da v1 (preparado para evoluir)

Exportação de dados (DataExport), CMP/cookie banner, gestão granular de cookies, retenção legal
automatizada por tipo, anonimização avançada de logs antigos, anonimização fiscal, hard delete de
pedidos, confirmação por e-mail/2FA para exclusão, denylist de JWT e workflow jurídico completo.

## Exportação de dados e LGPD (ADR-047)

A exportação administrativa (CSV/XLSX) respeita a anonimização: cliente anonimizado sai como "Cliente
Anonimizado", **sem** e-mail/telefone/documento, **inclusive nos pedidos** (join ao cliente atual — o
snapshot histórico não reidentifica). **CPF/CNPJ só é exportado para Administrator**. Nunca são
exportados dados de cartão, tokens ou metadata técnica. Toda exportação é auditada. Ver `exports.md`.
