# Relatório — Correções + Auditoria (2026-06-25)

Sprint de correção/hardening sobre dois repositórios:

- **Backend** (.NET 8): `claude-code-ecommerce-plan` — branch `fix/correcoes-auditoria`
- **Frontend** (admin-panel/storefront): `ecommerce-frontend` — branch `fix/correcoes-auditoria`

Entrega incremental por prioridade. Todos os itens com testes automatizados verdes.
**Backend:** 821 unit + 313 integração. **Frontend (admin):** 166 testes, lint e build limpos.

| # | Item | Status | Commits |
|---|------|--------|---------|
| 3 | Login de novo admin | ✅ | `d52d287` |
| 1 | Timeout no upload de imagens | ✅ | `7a82cc1` (back) · `5226561` (front) |
| 5 | Regra de emissão de NF | ✅ | `3ce4f43` |
| 2 | Busca de pedido por número/cliente | ✅ | `5957784` (back) · `21d873b` (front) |
| 6 | Auditoria de Produtos | ✅ | `9a426cb` |
| 4 | MFA/2FA (TOTP) | ✅ | `deb648a` (back) · `33161b4` (front) |
| — | Ajuste de testes (#1/#3) | ✅ | `17e3f8c` |

---

## #3 — Novo admin não conseguia logar

**Problema/diagnóstico (reproduzido ao vivo):** o fluxo criar → senha temporária →
login → troca de senha **já funcionava**. O defeito real era de diagnóstico: uma conta
**inativa**, mesmo com a senha correta, recebia o mesmo `401 "Credenciais inválidas"` de
senha errada. Os dois usuários criados pelo solicitante estavam inativos no banco — daí o
"login falha" sem explicação.

**Impacto:** operador não conseguia entender por que um usuário recém-criado (ou desativado)
não logava.

**Solução:** o estado inativo passa a ser revelado **somente após** a verificação
bem-sucedida da senha (sem enumeração de contas) → `403` com `code=account_inactive` e
mensagem orientando a reativar a conta. Senha errada em conta inativa continua `401` genérico.

**Arquivos:** `AdminLoginCommand.cs` (nova `InactiveAdminAccountException` + reordenação),
`AdminAuthController.cs` (mapeamento 403). O frontend já exibia `error.message` — sem mudança.

**Testes:** unit (inativa+senha correta → `InactiveAdminAccountException`; inativa+senha errada
→ `InvalidCredentialsException`); integração (403 `account_inactive`; 401 anti-enumeração).

---

## #1 — Timeout no upload de imagens

**Problema/causa-raiz:** limite efetivo de **5 MB** (os `appsettings.Development/Production`
sobrescreviam o base) rejeitava arquivos de 10 MB; timeout do axios **15 s global**; timeout
de storage **15 s**.

**Impacto:** upload de imagens de produto falhava/expirava.

**Solução:**
- Limite `MaxUploadSizeMb` 5 → **15 MB** (base + Development + Production + defaults no código).
- Resilience `Storage.TimeoutSeconds` 15 → **60 s**.
- Frontend: timeout dedicado de **120 s** no upload, barra de progresso (`onUploadProgress`),
  limite do componente alinhado (15 MB) e mensagens amigáveis (413/timeout).
- **Logs estruturados** no handler de upload (início, tamanho, duração, sucesso, cancelamento/timeout, falha).

**Arquivos:** `appsettings*.json`, `StorageUploadOptions.cs`, `StorageOptions.cs`,
`AddProductImageCommand.cs`; front: `services.ts`, `hooks.ts`, `ProductImageUpload.tsx`.

**Testes:** integração com upload ~8,6 MB (> antigo limite, < novo) → 201 + WebP; unit do validador.

---

## #5 — Regra incorreta de emissão de Nota Fiscal

**Problema:** era possível mudar o pedido para `InvoiceIssued` sem nenhuma NF válida associada.

**Impacto:** integridade — pedido "Nota Fiscal Emitida" sem nota fiscal real.

**Solução:** novo `IOrderInvoiceRepository.HasValidInvoiceAsync` (NF ativa **e** não cancelada) e
validação cross-aggregate no `ChangeOrderStatusCommandHandler` → `BusinessRuleException`
(`409`, `code=invoice_required_for_issuance`).

**Arquivos:** `IOrderInvoiceRepository.cs`, `OrderInvoiceRepository.cs`, `ChangeOrderStatusCommand.cs`.

**Testes:** unit (sem NF → 409; com NF → emite); integração (emitir sem NF → 409, status
permanece `AwaitingInvoice`; fluxo feliz cria a NF antes).

---

## #2 — Alterar NF buscando por número/cliente

**Problema:** a tela de NF exigia o `OrderId` (GUID interno).

**Impacto:** UX — admin precisava conhecer identificadores internos.

**Solução:** novo `GET /api/orders/lookup` (autocomplete) casando o termo com número do pedido
ou nome do cliente (ILike) e, quando o termo é um e-mail válido, com o e-mail (igualdade — o
value object convertido não traduz ILike). No admin, `OrderCombobox` (debounce + busca)
substitui o input de GUID; deep-link `?orderId=` continua exibindo o pedido pré-selecionado.

**Arquivos:** back: `IOrderRepository.cs`, `OrderRepository.cs`, `SearchOrdersForLookupQuery.cs`,
`OrderLookupDto.cs`, `OrdersController.cs`; front: `OrderCombobox.tsx`, `features/orders/*`,
`InvoiceFormPage.tsx`.

**Testes:** integração (busca por número e nome; cliente → 403); componente do combobox (MSW).

---

## #6 — Auditoria do módulo de Produtos

**Resultado:** módulo robusto. Regras obrigatórias **já implementadas e cobertas**: SKU único
(índice parcial), categoria obrigatória/não removida, preço > 0, estoque ≥ 0, inativo bloqueia
venda, soft delete/restore. Lacunas de teste preenchidas:

- editar SKU para um já usado por outro produto → `ValidationException`;
- manter o próprio SKU é no-op (não consulta unicidade);
- restaurar com SKU em uso por outro ativo → `BusinessRuleException`;
- restaurar (happy path) limpa o soft delete.

**Arquivos:** `tests/Store.UnitTests/Application/Products/ProductHandlerTests.cs`.

**Recomendação (fora do escopo das regras obrigatórias):** SEO (slug/meta) não existe no módulo
de produtos — registrar como melhoria futura.

---

## #4 — MFA/2FA (TOTP) — feature nova

**Contexto:** o item reportava "Erro de validação" ao confirmar o "código de dois fatores",
mas **não havia nenhum MFA/2FA** no sistema. Construído do zero (aprovado).

**Solução (backend):**
- Domínio: `AdminUser` com 2FA (segredo TOTP pendente até confirmação) e códigos de backup
  (entidade `AdminTwoFactorBackupCode`, hash, uso único).
- Infra: `TotpService` (RFC 6238, HMAC-SHA1, 6 dígitos, ±1 janela) + Base32; migração
  `AddAdminTwoFactor` (colunas + tabela).
- Application: `StartTwoFactorSetup`, `ConfirmTwoFactorSetup`, `DisableTwoFactor`,
  `VerifyAdminTwoFactor`. Login com 2FA não conclui — emite um desafio.
- API: `/2fa/setup`, `/2fa/confirm`, `/2fa/disable`, `/2fa` (conclui o login). Desafio é um JWT
  curto (5 min) sem role Admin. **Mensagens específicas** (`code=invalid_2fa_code`) resolvem o
  "Erro de validação" genérico.

**Solução (frontend):** tela de desafio no login (`/login/2fa`); tela de configuração
(`/security`) com QR (qrcode.react) + chave manual + confirmação + códigos de backup +
desativar; link "Segurança" no menu do usuário.

**Testes:** integração ponta-a-ponta (setup→confirm→login→verify TOTP; código errado → 401;
backup code de uso único; disable); domínio (invariantes 2FA); componente (tela de desafio).

**Pontos de melhoria futura (produção):**
- **Cifrar o segredo TOTP:** hoje `TwoFactorSecret` é guardado como texto. Em produção,
  cifrar em repouso (ex.: ASP.NET Data Protection / KMS).
- **Migração em HML/PRD:** o auto-migrate foi habilitado **apenas em Development**
  (`Program.cs`, guardado por `IsDevelopment()`). Para HML/PRD, incluir
  `dotnet ef database update` no pipeline de deploy (não auto-migrar em produção).
- Rate limit de login admin: 5 tentativas / 15 min (vale também para `/2fa`).

---

## Como rodar / validar

```bash
# subir tudo (Postgres + API + Worker + frontends + túneis):
scripts/dev-up.sh
# testes backend:
dotnet test Store.sln
# testes/admin-panel:
cd <frontend>/frontend/admin-panel && npm run test && npm run lint && npm run build
```
